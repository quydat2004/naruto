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
