using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.World
{
    public sealed class LoadedChunkHandle
    {
        public GameObject root;
        public List<Mesh> ownedMeshes = new List<Mesh>();
        public int triangleCount;
        List<MeshRenderer> _largeShadowCasters;

        internal void RegisterLargeCaster(MeshRenderer renderer)
        {
            _largeShadowCasters ??= new List<MeshRenderer>();
            _largeShadowCasters.Add(renderer);
        }

        internal void SetLargeShadows(bool enabled)
        {
            if (_largeShadowCasters == null) return;
            foreach (var renderer in _largeShadowCasters)
                renderer.shadowCastingMode = enabled ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        public void Dispose()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            for (int i = 0; i < ownedMeshes.Count; i++)
                if (ownedMeshes[i] != null) UnityEngine.Object.Destroy(ownedMeshes[i]);
            ownedMeshes.Clear();
            root = null;
        }
    }

    /// <summary>
    /// Fast, zero-dependency binary .nchunk (NCZ1 + NCHK v1) streaming mesh loader.
    /// Reads pre-baked Unity-coordinate vertex-colored meshes from StreamingAssets/WorldChunks/
    /// in ~1-3ms per chunk, sets UInt32 index format when needed, applies Naruto/WorldCel &
    /// Naruto/WaterStylized materials, configures 1-sided shadows, and attaches MeshCollider
    /// strictly to walkable surface submeshes.
    /// </summary>
    public static class WorldChunkLoader
    {
        const byte FlagSurfaceCollider = 1;
        const byte FlagWater           = 2;
        const byte FlagFoliage         = 4;
        const byte FlagCastShadow      = 8;

        public static LoadedChunkHandle LoadChunk(
            string fullPath,
            string chunkName,
            Transform parent,
            Material worldMat,
            Material foliageMat,
            Material waterMat,
            bool attachColliders)
        {
            if (!File.Exists(fullPath))
                return null;

            byte[] fileBytes = File.ReadAllBytes(fullPath);
            if (fileBytes.Length < 8) return null;

            // Check NCZ1 header (raw deflate stream)
            if (fileBytes[0] != (byte)'N' || fileBytes[1] != (byte)'C' || fileBytes[2] != (byte)'Z' || fileBytes[3] != (byte)'1')
                return null;

            int rawSize = BitConverter.ToInt32(fileBytes, 4);
            byte[] raw = new byte[rawSize];
            using (var ms = new MemoryStream(fileBytes, 8, fileBytes.Length - 8))
            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
            {
                int offset = 0;
                while (offset < rawSize)
                {
                    int read = ds.Read(raw, offset, rawSize - offset);
                    if (read <= 0) break;
                    offset += read;
                }
            }

            var handle = new LoadedChunkHandle();
            var root = new GameObject(chunkName);
            root.transform.SetParent(parent, false);
            handle.root = root;

            int ptr = 0;
            // Verify NCHK header
            if (raw[0] != (byte)'N' || raw[1] != (byte)'C' || raw[2] != (byte)'H' || raw[3] != (byte)'K')
                return handle;
            ptr += 4;
            uint ver = BitConverter.ToUInt32(raw, ptr); ptr += 4;
            uint subCount = BitConverter.ToUInt32(raw, ptr); ptr += 4;
            if (ver != 1) return handle;

            for (int s = 0; s < subCount; s++)
            {
                byte flags = raw[ptr++];
                // boundsMin + boundsMax (6 floats = 24 bytes)
                float minX = BitConverter.ToSingle(raw, ptr); ptr += 4;
                float minY = BitConverter.ToSingle(raw, ptr); ptr += 4;
                float minZ = BitConverter.ToSingle(raw, ptr); ptr += 4;
                float maxX = BitConverter.ToSingle(raw, ptr); ptr += 4;
                float maxY = BitConverter.ToSingle(raw, ptr); ptr += 4;
                float maxZ = BitConverter.ToSingle(raw, ptr); ptr += 4;

                int vCount = (int)BitConverter.ToUInt32(raw, ptr); ptr += 4;
                int iCount = (int)BitConverter.ToUInt32(raw, ptr); ptr += 4;

                var verts = new Vector3[vCount];
                var norms = new Vector3[vCount];
                var cols  = new Color32[vCount];
                var idxs  = new int[iCount];

                for (int i = 0; i < vCount; i++)
                {
                    verts[i] = new Vector3(
                        BitConverter.ToSingle(raw, ptr),
                        BitConverter.ToSingle(raw, ptr + 4),
                        BitConverter.ToSingle(raw, ptr + 8));
                    ptr += 12;
                }
                for (int i = 0; i < vCount; i++)
                {
                    norms[i] = new Vector3(
                        BitConverter.ToSingle(raw, ptr),
                        BitConverter.ToSingle(raw, ptr + 4),
                        BitConverter.ToSingle(raw, ptr + 8));
                    ptr += 12;
                }
                for (int i = 0; i < vCount; i++)
                {
                    cols[i] = new Color32(raw[ptr], raw[ptr + 1], raw[ptr + 2], raw[ptr + 3]);
                    ptr += 4;
                }
                Buffer.BlockCopy(raw, ptr, idxs, 0, iCount * 4);
                ptr += iCount * 4;

                var mesh = new Mesh();
                mesh.name = $"{chunkName}_Sub{s}";
                if (vCount > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices = verts;
                mesh.normals = norms;
                mesh.colors32 = cols;
                mesh.SetTriangles(idxs, 0, false);

                Vector3 center = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
                Vector3 size   = new Vector3(Mathf.Max(0.1f, maxX - minX), Mathf.Max(0.1f, maxY - minY), Mathf.Max(0.1f, maxZ - minZ));
                mesh.bounds = new Bounds(center, size);
                mesh.UploadMeshData(!(attachColliders && (flags & FlagSurfaceCollider) != 0));

                handle.ownedMeshes.Add(mesh);
                handle.triangleCount += iCount / 3;

                var child = new GameObject($"{chunkName}_S{s}");
                child.transform.SetParent(root.transform, false);
                var mf = child.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                var mr = child.AddComponent<MeshRenderer>();
                bool isWater   = (flags & FlagWater) != 0;
                bool isFoliage = (flags & FlagFoliage) != 0;
                bool castShad  = (flags & FlagCastShadow) != 0;

                mr.sharedMaterial = isWater ? waterMat : (isFoliage ? foliageMat : worldMat);
                mr.shadowCastingMode = castShad ? ShadowCastingMode.On : ShadowCastingMode.Off;
                // A single village mesh can submit hundreds of thousands of triangles
                // to the shadow pass, even when only a small street is in range.
                if (castShad && iCount / 3 >= 50000) handle.RegisterLargeCaster(mr);
                mr.receiveShadows = !isWater;

                if (attachColliders && (flags & FlagSurfaceCollider) != 0 && iCount >= 3)
                {
                    var mc = child.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                }
            }

            return handle;
        }
    }
}
