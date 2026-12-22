using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Map
{
    /// <summary>
    /// Gate 4 Fog-of-War Exploration System:
    ///   - 2048x2048 R8 texture covering the entire 4000x4000m world (~1.95m/pixel)
    ///   - Starts completely shrouded EXCEPT a small soft circle (~135m) around Konoha spawn
    ///   - Soft Gaussian circular brush (~105m radius) — NEVER square chunk reveals
    ///   - Stamps ONLY when player travels >5.0m (near-zero FPS impact!)
    ///   - High-altitude Observation Viewpoints trigger wide ~380m scan reveal + banner event
    ///   - Persists to versioned compressed binary file (fog_slotN.bin + .bak, NEVER PlayerPrefs!)
    /// </summary>
    public sealed class FogOfWarSystem : MonoBehaviour
    {
        public static FogOfWarSystem Instance { get; private set; }

        public const int FogResolution = 2048;
        public const uint SaveMagicVersion = 1;
        public const float DefaultRevealRadiusMeters = 105f;
        public const float ViewpointRevealRadiusMeters = 380f;
        public const float StampMoveThresholdMeters = 5.0f;

        public Transform trackedPlayer;
        public Texture2D FogTexture { get; private set; }

        public HashSet<string> DiscoveredRegions { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedShrines  { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ActivatedViewpoints { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public event Action<string, string> OnDiscoveryAnnouncement; // (titleVi, subtitleVi)
        public event Action OnFogUpdated;

        byte[] _fogPixels;
        Vector3 _lastStampPos = new Vector3(99999f, 0f, 99999f);
        bool _dirty;
        float _uploadTimer;
        int _stampCount;

        public int StampCount => _stampCount;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeNewGameFog();
        }

        public void InitializeNewGameFog()
        {
            if (_fogPixels == null || _fogPixels.Length != FogResolution * FogResolution)
                _fogPixels = new byte[FogResolution * FogResolution];
            else
                Array.Clear(_fogPixels, 0, _fogPixels.Length);

            if (FogTexture == null)
            {
                FogTexture = new Texture2D(FogResolution, FogResolution, TextureFormat.R8, false, true);
                FogTexture.name = "FogOfWar_2048_R8";
                FogTexture.wrapMode = TextureWrapMode.Clamp;
                FogTexture.filterMode = FilterMode.Bilinear;
            }

            DiscoveredRegions.Clear();
            ActivatedShrines.Clear();
            ActivatedViewpoints.Clear();
            _stampCount = 0;

            // Only Konoha spawn area is softly revealed at New Game! Every other region starts completely hidden!
            Vector3 konohaSpawn = new Vector3(0f, 2f, -145f);
            StampCircleInternal(konohaSpawn, 140f, softEdge: true);
            DiscoveredRegions.Add("Konoha");
            ActivatedShrines.Add("Konoha");
            _lastStampPos = konohaSpawn;

            UploadTextureImmediate();
        }

        void Update()
        {
            if (trackedPlayer == null)
            {
                if (WorldChunkStreamer.Instance != null && WorldChunkStreamer.Instance.focusTarget != null)
                    trackedPlayer = WorldChunkStreamer.Instance.focusTarget;
                else
                    return;
            }

            Vector3 pos = trackedPlayer.position;
            Vector2 d = new Vector2(pos.x - _lastStampPos.x, pos.z - _lastStampPos.z);
            if (d.sqrMagnitude >= StampMoveThresholdMeters * StampMoveThresholdMeters)
            {
                _lastStampPos = pos;
                RevealAtPosition(pos, DefaultRevealRadiusMeters);
                CheckRegionShrineAndViewpointDiscovery(pos);
            }

            if (_dirty)
            {
                _uploadTimer -= Time.unscaledDeltaTime;
                if (_uploadTimer <= 0f)
                {
                    UploadTextureImmediate();
                    _uploadTimer = 0.28f; // Smooth cadence avoiding redundant 4MB uploads on Intel UHD
                }
            }
        }

        public void RevealAtPosition(Vector3 worldPos, float radiusMeters, bool immediateUpload = false)
        {
            StampCircleInternal(worldPos, radiusMeters, softEdge: true);
            _stampCount++;
            if (immediateUpload) UploadTextureImmediate();
        }

        public bool ActivateObservationViewpoint(string regionId)
        {
            var r = WorldRegionCatalog.FindById(regionId);
            if (r == null) return false;

            bool firstTime = ActivatedViewpoints.Add(r.regionId);
            DiscoveredRegions.Add(r.regionId);
            ActivatedShrines.Add(r.regionId);
            RevealAtPosition(r.unityCenter, ViewpointRevealRadiusMeters, immediateUpload: true);

            if (firstTime)
                OnDiscoveryAnnouncement?.Invoke($"Đài Quan Sát: {r.displayNameVi}", "Mở rộng bản đồ vùng • Đã mở điểm Dịch Chuyển Nhanh");
            return firstTime;
        }

        public bool IsWorldPositionRevealed(Vector3 worldPos, float threshold01 = 0.25f)
        {
            if (_fogPixels == null) return false;
            Vector2 uv = WorldRegionCatalog.WorldToMapUV(worldPos);
            int px = Mathf.Clamp(Mathf.RoundToInt(uv.x * (FogResolution - 1)), 0, FogResolution - 1);
            int py = Mathf.Clamp(Mathf.RoundToInt(uv.y * (FogResolution - 1)), 0, FogResolution - 1);
            return (_fogPixels[py * FogResolution + px] / 255f) >= threshold01;
        }

        public bool IsRegionIconVisible(string regionId)
        {
            if (DiscoveredRegions.Contains(regionId) || ActivatedShrines.Contains(regionId))
                return true;
            var r = WorldRegionCatalog.FindById(regionId);
            return r != null && IsWorldPositionRevealed(r.unityCenter, 0.30f);
        }

        public bool CanFastTravelTo(string regionId)
        {
            return ActivatedShrines.Contains(regionId);
        }

        public float GetRegionExplorationPercent(string regionId)
        {
            var r = WorldRegionCatalog.FindById(regionId);
            if (r == null || _fogPixels == null) return 0f;

            Vector2 centerUv = WorldRegionCatalog.WorldToMapUV(r.unityCenter);
            int cx = Mathf.RoundToInt(centerUv.x * (FogResolution - 1));
            int cy = Mathf.RoundToInt(centerUv.y * (FogResolution - 1));
            int radPx = Mathf.Max(8, Mathf.RoundToInt((r.regionRadius / WorldRegionCatalog.WorldSizeMeters) * FogResolution));

            int minX = Mathf.Max(0, cx - radPx);
            int maxX = Mathf.Min(FogResolution - 1, cx + radPx);
            int minY = Mathf.Max(0, cy - radPx);
            int maxY = Mathf.Min(FogResolution - 1, cy + radPx);
            int r2 = radPx * radPx;

            long total = 0;
            long revealed = 0;
            // Stride 4px for instant <0.1ms computation
            for (int y = minY; y <= maxY; y += 4)
            {
                int dy = y - cy;
                int row = y * FogResolution;
                for (int x = minX; x <= maxX; x += 4)
                {
                    int dx = x - cx;
                    if (dx * dx + dy * dy > r2) continue;
                    total++;
                    if (_fogPixels[row + x] >= 120) revealed++;
                }
            }
            return total > 0 ? Mathf.Clamp(revealed * 100f / total, 0f, 100f) : 0f;
        }

        public float GetGlobalExplorationPercent()
        {
            if (_fogPixels == null) return 0f;
            long total = 0;
            long revealed = 0;
            for (int i = 0; i < _fogPixels.Length; i += 64)
            {
                total++;
                if (_fogPixels[i] >= 120) revealed++;
            }
            return total > 0 ? Mathf.Clamp(revealed * 100f / total, 0f, 100f) : 0f;
        }

        public void CheckRegionShrineAndViewpointDiscovery(Vector3 pos)
        {
            var regions = WorldRegionCatalog.AllRegions;
            for (int i = 0; i < regions.Count; i++)
            {
                var r = regions[i];
                float distCenter = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(r.unityCenter.x, r.unityCenter.z));
                if (distCenter <= r.regionRadius * 0.85f && DiscoveredRegions.Add(r.regionId))
                {
                    OnDiscoveryAnnouncement?.Invoke($"Khám phá vùng mới: {r.displayNameVi}", r.subtitleVi);
                }

                float distShrine = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(r.fastTravelPos.x, r.fastTravelPos.z));
                if (distShrine <= 42f && ActivatedShrines.Add(r.regionId))
                {
                    OnDiscoveryAnnouncement?.Invoke($"Mở Dịch Chuyển Nhanh: {r.displayNameVi}", "Có thể chọn trên Bản Đồ (M) để dịch chuyển");
                }

                float distView = Vector3.Distance(pos, r.viewpointPos);
                if (distView <= 34f && !ActivatedViewpoints.Contains(r.regionId))
                {
                    ActivateObservationViewpoint(r.regionId);
                }
            }
        }

        void StampCircleInternal(Vector3 worldPos, float radiusMeters, bool softEdge)
        {
            Vector2 uv = WorldRegionCatalog.WorldToMapUV(worldPos);
            int cx = Mathf.RoundToInt(uv.x * (FogResolution - 1));
            int cy = Mathf.RoundToInt(uv.y * (FogResolution - 1));
            float radPxF = (radiusMeters / WorldRegionCatalog.WorldSizeMeters) * FogResolution;
            int radPx = Mathf.CeilToInt(radPxF);
            float invRad = 1f / Mathf.Max(1f, radPxF);

            int minX = Mathf.Max(0, cx - radPx);
            int maxX = Mathf.Min(FogResolution - 1, cx + radPx);
            int minY = Mathf.Max(0, cy - radPx);
            int maxY = Mathf.Min(FogResolution - 1, cy + radPx);

            bool changed = false;
            for (int y = minY; y <= maxY; y++)
            {
                float dy = (y - cy) * invRad;
                float dy2 = dy * dy;
                int row = y * FogResolution;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = (x - cx) * invRad;
                    float d2 = dx * dx + dy2;
                    if (d2 >= 1f) continue;

                    float d = Mathf.Sqrt(d2);
                    // True GLSL smoothstep(0.55, 1.0, d): core 0..0.55 is 100% crystal-clear (255), feathering softly to 0 at edge!
                    float v = 1f;
                    if (softEdge && d > 0.55f)
                    {
                        float t = Mathf.Clamp01((d - 0.55f) / 0.45f);
                        v = 1f - (t * t * (3f - 2f * t));
                    }
                    byte bVal = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                    int idx = row + x;
                    if (bVal > _fogPixels[idx])
                    {
                        _fogPixels[idx] = bVal;
                        changed = true;
                    }
                }
            }

            if (changed) _dirty = true;
        }

        public void UploadTextureImmediate()
        {
            if (FogTexture == null || _fogPixels == null) return;
            FogTexture.LoadRawTextureData(_fogPixels);
            FogTexture.Apply(false, false);
            _dirty = false;
            OnFogUpdated?.Invoke();
        }

        // === BINARY VERSIONED SAVE / LOAD (NEVER PlayerPrefs!) ===
        public static string GetFogSavePath(int slotIndex)
        {
            string dir = Path.Combine(Application.persistentDataPath, "Saves");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, $"fog_slot{slotIndex}.bin");
        }

        public bool SaveFogToFile(string filePath)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                string tmpPath = filePath + ".tmp";
                string bakPath = filePath + ".bak";

                using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write))
                using (var bw = new BinaryWriter(fs))
                {
                    bw.Write((byte)'N'); bw.Write((byte)'F'); bw.Write((byte)'O'); bw.Write((byte)'G');
                    bw.Write(SaveMagicVersion);
                    bw.Write((uint)FogResolution);
                    bw.Write((uint)FogResolution);

                    // Write string sets
                    WriteStringSet(bw, DiscoveredRegions);
                    WriteStringSet(bw, ActivatedShrines);
                    WriteStringSet(bw, ActivatedViewpoints);

                    // Deflate-compress the 4MB R8 pixel buffer (~10-60 KB on disk!)
                    using (var compMs = new MemoryStream())
                    {
                        using (var ds = new DeflateStream(compMs, System.IO.Compression.CompressionLevel.Fastest, true))
                            ds.Write(_fogPixels, 0, _fogPixels.Length);
                        byte[] compBytes = compMs.ToArray();
                        bw.Write(compBytes.Length);
                        bw.Write(compBytes);
                    }
                }

                if (File.Exists(filePath))
                    File.Copy(filePath, bakPath, true);
                File.Copy(tmpPath, filePath, true);
                File.Delete(tmpPath);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FOG_SAVE] Failed to save fog binary {filePath}: {ex.Message}");
                return false;
            }
        }

        public bool LoadFogFromFile(string filePath)
        {
            if (TryLoadSingleFile(filePath)) return true;
            string bak = filePath + ".bak";
            if (File.Exists(bak) && TryLoadSingleFile(bak))
            {
                Debug.LogWarning($"[FOG_LOAD] Restored fog map from backup {bak}");
                return true;
            }
            return false;
        }

        bool TryLoadSingleFile(string path)
        {
            if (!File.Exists(path)) return false;
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
                using (var br = new BinaryReader(fs))
                {
                    byte m0 = br.ReadByte(), m1 = br.ReadByte(), m2 = br.ReadByte(), m3 = br.ReadByte();
                    if (m0 != (byte)'N' || m1 != (byte)'F' || m2 != (byte)'O' || m3 != (byte)'G')
                        return false;
                    uint ver = br.ReadUInt32();
                    uint w = br.ReadUInt32();
                    uint h = br.ReadUInt32();
                    if (ver != SaveMagicVersion || w != FogResolution || h != FogResolution)
                        return false;

                    ReadStringSet(br, DiscoveredRegions);
                    ReadStringSet(br, ActivatedShrines);
                    ReadStringSet(br, ActivatedViewpoints);

                    int compLen = br.ReadInt32();
                    byte[] compBytes = br.ReadBytes(compLen);
                    if (_fogPixels == null || _fogPixels.Length != FogResolution * FogResolution)
                        _fogPixels = new byte[FogResolution * FogResolution];

                    using (var ms = new MemoryStream(compBytes))
                    using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
                    {
                        int off = 0;
                        while (off < _fogPixels.Length)
                        {
                            int r = ds.Read(_fogPixels, off, _fogPixels.Length - off);
                            if (r <= 0) break;
                            off += r;
                        }
                    }
                }
                UploadTextureImmediate();
                return true;
            }
            catch
            {
                return false;
            }
        }

        static void WriteStringSet(BinaryWriter bw, HashSet<string> set)
        {
            bw.Write(set.Count);
            foreach (var s in set) bw.Write(s ?? "");
        }

        static void ReadStringSet(BinaryReader br, HashSet<string> set)
        {
            set.Clear();
            int n = br.ReadInt32();
            for (int i = 0; i < n; i++) set.Add(br.ReadString());
        }
    }
}
