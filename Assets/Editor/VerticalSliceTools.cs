using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NarutoGame.EditorTools
{
    public static class VerticalSliceTools
    {
        public static void RebuildAllAndBuildWin64V5()
        {
            Debug.Log("[V5_PIPELINE] === STEP 1/4: ImportAndBuildVerticalSliceScene ===");
            VerticalSliceSceneBuilder.ImportAndBuildVerticalSliceScene();

            Debug.Log("[V5_PIPELINE] === STEP 2/4: UpgradeAllTeam7AndCastAssets ===");
            AnimVFXUpgradeBuilder.UpgradeAllTeam7AndCastAssets();

            Debug.Log("[V5_PIPELINE] === STEP 3/4: AuditAllCharacterRigsAndClips ===");
            AuditAllCharacterRigsAndClips();

            Debug.Log("[V5_PIPELINE] === STEP 4/4: BuildVerticalSliceWin64 ===");
            VerticalSliceSceneBuilder.BuildVerticalSliceWin64();

            Debug.Log("[V5_PIPELINE] === ALL 4 STEPS SUCCEEDED CLEANLY! ===");
        }

        public static void ReimportKeyTexturesAndBuildWin64()
        {
            string[] dirs =
            {
                "Assets/Game/VerticalSlice/NarutoV2/Textures",
                "Assets/Game/VerticalSlice/Textures"
            };
            int updated = 0;
            foreach (var dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                bool isHero = dir.Contains("NarutoV2");
                foreach (var full in Directory.GetFiles(dir, "*.png"))
                {
                    string p = full.Replace('\\', '/');
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    bool isSky = p.Contains("Sky_");
                    bool isUi = p.Contains("Portrait_") || p.Contains("Icon_");
                    ti.mipMapBias = isHero ? -0.15f : 0f;
                    ti.anisoLevel = isHero ? 8 : (isUi ? 1 : 6);
                    ti.SaveAndReimport();
                    updated++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[V6C_BUILD] Reimported {updated} key textures (balanced crispness + Intel UHD cache efficiency).");
            VerticalSliceSceneBuilder.BuildVerticalSliceWin64();
        }

        public static void AuditAllCharacterRigsAndClips()
        {
            string outDir = "Docs/HeroV5_Verify";
            Directory.CreateDirectory(outDir);
            string reportPath = Path.Combine(outDir, "full_character_audit_v5.txt");
            var sb = new StringBuilder();
            sb.AppendLine("=== V5 FULL CHARACTER RIG, SKIN WEIGHT & ANIMATION AUDIT ===");
            sb.AppendLine();

            string[] heroFbxs =
            {
                "Assets/Game/VerticalSlice/NarutoV2/Naruto_Hero_V2.fbx",
                "Assets/Game/Characters/NarutoHero/Naruto_Hero.fbx",
                "Assets/Game/Characters/SasukeHero/Sasuke_Hero.fbx",
                "Assets/Game/Characters/SakuraHero/Sakura_Hero.fbx",
                "Assets/Game/Characters/KakashiHero/Kakashi_Hero.fbx",
            };

            foreach (var fbxPath in heroFbxs)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (go == null) { sb.AppendLine($"MISSING: {fbxPath}"); continue; }
                var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
                var avatar = assets.OfType<Avatar>().FirstOrDefault();
                var clips = assets.OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(c => c.name).ToList();

                sb.AppendLine($"--- HERO FBX: {fbxPath} ---");
                bool valid = avatar != null && avatar.isValid;
                bool human = avatar != null && avatar.isHuman;
                int fingerCount = avatar != null && avatar.humanDescription.human != null
                    ? avatar.humanDescription.human.Count(h => h.humanName.Contains("Proximal") || h.humanName.Contains("Intermediate") || h.humanName.Contains("Distal"))
                    : 0;
                int humanCount = avatar != null && avatar.humanDescription.human != null ? avatar.humanDescription.human.Length : 0;
                sb.AppendLine($"  Avatar: valid={valid}, human={human}, clips={clips.Count}, humanBones={humanCount} (fingers={fingerCount}/30)");

                var usedBones = new HashSet<string>();
                var allBones = new HashSet<string>();
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!smr.name.EndsWith("_LOD0", StringComparison.OrdinalIgnoreCase)) continue;
                    var mesh = smr.sharedMesh;
                    var bones = smr.bones;
                    if (mesh == null || bones == null) continue;
                    foreach (var b in bones) if (b != null) allBones.Add(b.name);
                    var bws = mesh.boneWeights;
                    int unweighted = 0;
                    for (int vi = 0; vi < bws.Length; vi++)
                    {
                        var bw = bws[vi];
                        float sum = bw.weight0 + bw.weight1 + bw.weight2 + bw.weight3;
                        if (sum < 0.01f) unweighted++;
                        if (bw.weight0 > 0.001f && bw.boneIndex0 < bones.Length && bones[bw.boneIndex0] != null) usedBones.Add(bones[bw.boneIndex0].name);
                        if (bw.weight1 > 0.001f && bw.boneIndex1 < bones.Length && bones[bw.boneIndex1] != null) usedBones.Add(bones[bw.boneIndex1].name);
                        if (bw.weight2 > 0.001f && bw.boneIndex2 < bones.Length && bones[bw.boneIndex2] != null) usedBones.Add(bones[bw.boneIndex2].name);
                        if (bw.weight3 > 0.001f && bw.boneIndex3 < bones.Length && bones[bw.boneIndex3] != null) usedBones.Add(bones[bw.boneIndex3].name);
                    }
                    sb.AppendLine($"  Mesh {smr.name}: verts={mesh.vertexCount}, tris={mesh.triangles.Length / 3}, bones={bones.Length}, unweightedVerts={unweighted}");
                }

                // Ignore pure attachment sockets (*Socket) when reporting zero-weight deform bones
                var zeroWeight = allBones.Where(b => !usedBones.Contains(b) && !b.EndsWith("Socket", StringComparison.OrdinalIgnoreCase)).OrderBy(b => b).ToList();
                sb.AppendLine($"  ZERO-WEIGHT DEFORM BONES ({zeroWeight.Count}): {string.Join(", ", zeroWeight)}");

                // Measure T-Pose Foot & Hand X Symmetry on instantiated prefab
                var inst = UnityEngine.Object.Instantiate(go);
                var anim = inst.GetComponent<Animator>();
                if (anim != null && anim.isHuman)
                {
                    var lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                    var rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                    var lh = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                    var rh = anim.GetBoneTransform(HumanBodyBones.RightHand);
                    if (lf != null && rf != null && lh != null && rh != null)
                        sb.AppendLine($"  Rest T-Pose Symmetry: LF.x={lf.position.x:F3}, RF.x={rf.position.x:F3}, LH.x={lh.position.x:F3}, RH.x={rh.position.x:F3}, LF.y={lf.position.y:F3}, RF.y={rf.position.y:F3}");
                }
                UnityEngine.Object.DestroyImmediate(inst);

                sb.AppendLine($"  Clips ({clips.Count}): {string.Join(", ", clips.Select(c => $"{c.name}({c.length:F2}s)"))}");
                sb.AppendLine();
            }

            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[V5_AUDIT] Wrote full character rig & animation audit -> {reportPath}");
        }

        public static void AuditSceneGeometry()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(VerticalSliceSceneBuilder.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var sb = new StringBuilder();
            sb.AppendLine("=== VERTICAL SLICE SCENE GEOMETRY & SHADOW AUDIT ===");
            long totalTris = 0, shadowTris = 0;
            int totalRends = 0, shadowRends = 0;
            var byRoot = new Dictionary<string, (int rends, long tris, int shRends, long shTris)>();
            var topMeshes = new List<(long tris, string name, bool shadow, string mat, bool hasLod)>();

            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
            {
                Mesh mesh = null;
                if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;
                else if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                if (mesh == null) continue;
                long tris = 0;
                for (int s = 0; s < mesh.subMeshCount; s++) tris += mesh.GetIndexCount(s) / 3;
                bool casts = r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off;
                totalRends++; totalTris += tris;
                if (casts) { shadowRends++; shadowTris += tris; }

                Transform t = r.transform;
                string rootKey = t.name;
                while (t.parent != null && t.parent.name != "Konoha_VerticalSlice_World")
                    t = t.parent;
                rootKey = t.parent != null ? t.name : t.root.name;

                byRoot.TryGetValue(rootKey, out var cur);
                byRoot[rootKey] = (cur.rends + 1, cur.tris + tris, cur.shRends + (casts ? 1 : 0), cur.shTris + (casts ? tris : 0));
                bool hasLod = r.GetComponentInParent<LODGroup>() != null;
                string matName = r.sharedMaterial ? r.sharedMaterial.name : "NONE";
                topMeshes.Add((tris, $"{rootKey}/{r.name}", casts, matName, hasLod));
            }

            sb.AppendLine($"TOTAL Renderers={totalRends}, Tris={totalTris:N0} | ShadowCasters={shadowRends}, ShadowTris={shadowTris:N0}");
            sb.AppendLine();
            sb.AppendLine("--- BY ROOT GROUP ---");
            foreach (var kv in byRoot.OrderByDescending(k => k.Value.tris))
                sb.AppendLine($"  {kv.Key,-38} Rends={kv.Value.rends,4} Tris={kv.Value.tris,10:N0} | ShRends={kv.Value.shRends,4} ShTris={kv.Value.shTris,10:N0}");

            sb.AppendLine();
            sb.AppendLine("--- TOP 30 MESHES BY TRIANGLES ---");
            foreach (var m in topMeshes.OrderByDescending(x => x.tris).Take(30))
                sb.AppendLine($"  {m.tris,9:N0} tris | sh={(m.shadow ? "Y" : "N")} | lod={(m.hasLod ? "Y" : "N")} | mat={m.mat,-28} | {m.name}");

            Directory.CreateDirectory("Logs");
            string outPath = "Logs/scene_geometry_audit.txt";
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[SCENE_AUDIT] Wrote {outPath} | TotalTris={totalTris:N0}, ShadowTris={shadowTris:N0}");
        }

        [MenuItem("Tools/Naruto/Vertical Slice - Optimize Konoha Spatial Cells (Smart Grid + Static Batching)")]
        public static void OptimizeKonohaSpatialCells()
        {
            const string cellDir = "Assets/Game/VerticalSlice/Konoha/SpatialCells";
            Directory.CreateDirectory(cellDir);

            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                VerticalSliceSceneBuilder.ScenePath,
                UnityEditor.SceneManagement.OpenSceneMode.Single);

            // Enable GPU instancing on VillagePalette.mat & mark all 316 VillageStreets cells BatchingStatic
            // so Unity's Static Batcher merges hundreds of street renderers into a handful of draw calls!
            var palMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/VerticalSlice/Architecture/VillagePalette.mat");
            if (palMat != null)
            {
                palMat.enableInstancing = true;
                EditorUtility.SetDirty(palMat);
            }

            var streetsRoot = GameObject.Find("Konoha_VerticalSlice_World/VillageStreets");
            int staticStreetCells = 0;
            if (streetsRoot != null)
            {
                foreach (var smr in streetsRoot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(smr.gameObject, StaticEditorFlags.BatchingStatic);
                    staticStreetCells++;
                }
            }

            // Restore HokageCliff to single draw (always in front when looking North; splitting adds draw calls for ~0% culling!)
            var allFilters = UnityEngine.Object.FindObjectsOfType<MeshFilter>(true);
            foreach (var f in allFilters)
            {
                if (f != null && f.name == "VS_Konoha_HokageCliff")
                {
                    var oldCliffCells = f.transform.Find("_SpatialCells");
                    if (oldCliffCells != null) UnityEngine.Object.DestroyImmediate(oldCliffCells.gameObject);
                    if (f.TryGetComponent<MeshRenderer>(out var cmr)) cmr.enabled = true;
                    string oldAsset = $"{cellDir}/VS_Konoha_HokageCliff_Cells.asset";
                    if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(oldAsset) != null)
                        AssetDatabase.DeleteAsset(oldAsset);
                }
            }

            // Smart per-mesh cell sizes: large enough to minimize draw calls, tight enough to cull out-of-frustum & shadow cascades!
            var targets = new (string name, float cellSize)[]
            {
                ("VS_Konoha_Landmarks",       104f),
                ("VS_Konoha_District_Center", 104f),
                ("VS_Konoha_District_West",   128f),
                ("VS_Konoha_District_East",   128f),
                ("VS_Konoha_FoliageCards",    140f)
            };

            int totalCellsCreated = 0;
            long totalTrisSplit = 0;

            foreach (var (targetName, cellSize) in targets)
            {
                MeshFilter mf = null;
                foreach (var f in allFilters)
                {
                    if (f != null && f.name == targetName && f.sharedMesh != null)
                    {
                        mf = f;
                        break;
                    }
                }
                if (mf == null)
                {
                    Debug.LogWarning($"[SPATIAL_SPLIT] Could not find MeshFilter '{targetName}' in scene.");
                    continue;
                }

                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;

                // Clean up previous spatial cells container if re-running
                var oldContainer = mf.transform.Find("_SpatialCells");
                if (oldContainer != null) UnityEngine.Object.DestroyImmediate(oldContainer.gameObject);

                Mesh src = mf.sharedMesh;
                Vector3[] verts = src.vertices;
                Vector3[] norms = src.normals;
                Vector4[] tangs = src.tangents;
                Vector2[] uvs   = src.uv;
                Vector2[] uvs2  = src.uv2;
                Color32[] cols  = src.colors32;
                if (verts == null || verts.Length == 0)
                {
                    Debug.LogWarning($"[SPATIAL_SPLIT] Mesh '{targetName}' has no readable vertices.");
                    continue;
                }

                bool hasN  = norms != null && norms.Length == verts.Length;
                bool hasT  = tangs != null && tangs.Length == verts.Length;
                bool hasU  = uvs   != null && uvs.Length   == verts.Length;
                bool hasU2 = uvs2  != null && uvs2.Length  == verts.Length;
                bool hasC  = cols  != null && cols.Length  == verts.Length;

                Material[] srcMats = mr.sharedMaterials;
                int subCount = src.subMeshCount;
                Matrix4x4 l2w = mf.transform.localToWorldMatrix;

                // Bucket every triangle by its world-space XZ centroid into 64m grid cells
                var cellTris = new Dictionary<(int gx, int gz), List<int>[]>();
                for (int s = 0; s < subCount; s++)
                {
                    int[] tris = src.GetTriangles(s);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        int i0 = tris[i], i1 = tris[i + 1], i2 = tris[i + 2];
                        Vector3 wCenter = l2w.MultiplyPoint3x4((verts[i0] + verts[i1] + verts[i2]) * (1f / 3f));
                        int gx = Mathf.FloorToInt(wCenter.x / cellSize);
                        int gz = Mathf.FloorToInt(wCenter.z / cellSize);
                        var key = (gx, gz);
                        if (!cellTris.TryGetValue(key, out var perSub))
                        {
                            perSub = new List<int>[subCount];
                            cellTris[key] = perSub;
                        }
                        if (perSub[s] == null) perSub[s] = new List<int>(256);
                        perSub[s].Add(i0);
                        perSub[s].Add(i1);
                        perSub[s].Add(i2);
                    }
                }

                if (cellTris.Count <= 1)
                {
                    mr.enabled = true;
                    continue;
                }

                string assetPath = $"{cellDir}/{targetName}_Cells.asset";
                if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath) != null)
                    AssetDatabase.DeleteAsset(assetPath);

                var container = new GameObject("_SpatialCells");
                container.transform.SetParent(mf.transform, false);

                Mesh rootAssetMesh = null;
                int cellIdx = 0;
                foreach (var kv in cellTris.OrderBy(k => k.Key.gx).ThenBy(k => k.Key.gz))
                {
                    var key = kv.Key;
                    var perSub = kv.Value;

                    var remap = new Dictionary<int, int>(1024);
                    var cVerts = new List<Vector3>(1024);
                    var cNorms = hasN  ? new List<Vector3>(1024) : null;
                    var cTangs = hasT  ? new List<Vector4>(1024) : null;
                    var cUvs   = hasU  ? new List<Vector2>(1024) : null;
                    var cUvs2  = hasU2 ? new List<Vector2>(1024) : null;
                    var cCols  = hasC  ? new List<Color32>(1024) : null;

                    var outSubs = new List<int[]>(subCount);
                    var outMats = new List<Material>(subCount);
                    long cellTriCount = 0;

                    for (int s = 0; s < subCount; s++)
                    {
                        var list = perSub[s];
                        if (list == null || list.Count == 0) continue;
                        var remapped = new int[list.Count];
                        for (int k = 0; k < list.Count; k++)
                        {
                            int oldIdx = list[k];
                            if (!remap.TryGetValue(oldIdx, out int newIdx))
                            {
                                newIdx = cVerts.Count;
                                remap[oldIdx] = newIdx;
                                cVerts.Add(verts[oldIdx]);
                                if (hasN)  cNorms.Add(norms[oldIdx]);
                                if (hasT)  cTangs.Add(tangs[oldIdx]);
                                if (hasU)  cUvs.Add(uvs[oldIdx]);
                                if (hasU2) cUvs2.Add(uvs2[oldIdx]);
                                if (hasC)  cCols.Add(cols[oldIdx]);
                            }
                            remapped[k] = newIdx;
                        }
                        outSubs.Add(remapped);
                        outMats.Add(s < srcMats.Length ? srcMats[s] : (srcMats.Length > 0 ? srcMats[0] : null));
                        cellTriCount += remapped.Length / 3;
                    }

                    if (outSubs.Count == 0 || cVerts.Count == 0) continue;

                    var cellMesh = new Mesh
                    {
                        name = $"{targetName}_Cell_{key.gx}_{key.gz}",
                        indexFormat = cVerts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
                    };
                    cellMesh.SetVertices(cVerts);
                    if (hasN)  cellMesh.SetNormals(cNorms);
                    if (hasT)  cellMesh.SetTangents(cTangs);
                    if (hasU)  cellMesh.SetUVs(0, cUvs);
                    if (hasU2) cellMesh.SetUVs(1, cUvs2);
                    if (hasC)  cellMesh.SetColors(cCols);
                    cellMesh.subMeshCount = outSubs.Count;
                    for (int s = 0; s < outSubs.Count; s++)
                        cellMesh.SetTriangles(outSubs[s], s, false);
                    cellMesh.RecalculateBounds();

                    if (rootAssetMesh == null)
                    {
                        rootAssetMesh = cellMesh;
                        AssetDatabase.CreateAsset(rootAssetMesh, assetPath);
                    }
                    else
                    {
                        AssetDatabase.AddObjectToAsset(cellMesh, rootAssetMesh);
                    }

                    var cellGo = new GameObject($"{targetName}_Cell_{cellIdx++}_{key.gx}_{key.gz}");
                    cellGo.transform.SetParent(container.transform, false);
                    cellGo.layer = mf.gameObject.layer;
                    cellGo.AddComponent<MeshFilter>().sharedMesh = cellMesh;
                    var cmr = cellGo.AddComponent<MeshRenderer>();
                    cmr.sharedMaterials = outMats.ToArray();
                    cmr.shadowCastingMode = targetName == "VS_Konoha_FoliageCards"
                        ? UnityEngine.Rendering.ShadowCastingMode.Off
                        : mr.shadowCastingMode;
                    cmr.receiveShadows = mr.receiveShadows;
                    cmr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    cmr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    GameObjectUtility.SetStaticEditorFlags(cellGo, StaticEditorFlags.BatchingStatic);

                    totalCellsCreated++;
                    totalTrisSplit += cellTriCount;
                }

                // Disable monolithic parent renderer ONLY; parent MeshCollider stays 100% intact!
                mr.enabled = false;
                Debug.Log($"[SPATIAL_SPLIT] {targetName}: split into {cellIdx} cells ({cellSize}m grid).");
            }

            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SPATIAL_SPLIT] DONE! Created {totalCellsCreated} spatial cells totaling {totalTrisSplit:N0} tris; marked {staticStreetCells} VillageStreets cells BatchingStatic.");
        }

        public static void BuildDiagnosisBeforeWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();
            string outPath = "Builds/VS_Diagnosis_Before/Naruto_VSDiag_Before.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { Gate3OpenWorldBuilder.OpenWorldScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"Diagnosis Before build failed: {rep.summary.result}");
            Debug.Log($"[VS_DIAG_BUILD] Succeeded: {outPath} ({rep.summary.totalTime.TotalSeconds:F1}s)");
        }
    }
}
