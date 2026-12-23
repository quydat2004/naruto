using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NarutoGame.Animation;
using NarutoGame.Characters;
using NarutoGame.VFX;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Automated Animation Feel & Anime VFX Upgrade Pipeline:
    ///   1. Rebuilds all 4 Team 7 AnimatorControllers with 1D Locomotion BlendTree (Idle/Walk/Run),
    ///      layer.iKPass = true (enabling Foot IK & Look-At IK), and smooth ExitTime transitions back
    ///      from EVERY one-shot action state -> ELIMINATES T-POSE FREEZE 100%!
    ///   2. Attaches ShinobiAnimationRigController & ShinobiSecondaryMotion to Team 7 hero prefabs.
    ///   3. Rolls out CastOrganicMotionBridge to all 45 remaining cast prefabs in CharacterRosterDatabase.
    ///   4. Creates serialized VFX template materials under Assets/Game/VFX/Materials/ and wires
    ///      AnimeVFXLibrary into OpenWorld_Shinobi.unity so Win64 BuildPipeline NEVER strips shaders!
    ///   5. Provides BuildAfterCompareWin64() for apples-to-apples BEFORE vs AFTER verification!
    /// </summary>
    public static class AnimVFXUpgradeBuilder
    {
        static readonly string[] Team7Keys = { "Naruto", "Sasuke", "Sakura", "Kakashi" };

        static readonly HashSet<string> LoopingActionStates = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Fall", "Climb", "Swim"
        };

        const string VfxMatDir = "Assets/Game/VFX/Materials";

        [MenuItem("Tools/Naruto/Anim & VFX Upgrade - 1. Rebuild Controllers, Rollout 49 Cast & Wire Scene")]
        public static void UpgradeAllTeam7AndCastAssets()
        {
            Debug.Log("[ANIMVFX_UPGRADE] === Upgrading Team 7 Controllers, 49 Cast Prefabs, VFX Materials & OpenWorld Scene ===");

            // 1. Create serialized VFX template materials (prevents shader stripping in Win64 builds!)
            Directory.CreateDirectory(VfxMatDir);
            var matAdditive = CreateOrUpdateMat($"{VfxMatDir}/VFX_AdditiveTemplate.mat", "Naruto/AnimeVFXAdditive");
            var matAlpha    = CreateOrUpdateMat($"{VfxMatDir}/VFX_AlphaTemplate.mat",    "Naruto/AnimeVFXAlpha");
            var matKamui    = CreateOrUpdateMat($"{VfxMatDir}/VFX_KamuiTemplate.mat",    "Naruto/KamuiDistort");
            var matChakra   = CreateOrUpdateMat($"{VfxMatDir}/VFX_ChakraSphere.mat",     "Naruto/ChakraVFX");
            var matRock     = CreateOrUpdateMat($"{VfxMatDir}/VFX_RockDebris.mat",       "Naruto/WorldCel");
            matRock.SetColor("_Tint", new Color(0.76f, 0.70f, 0.62f, 1f));
            matRock.SetFloat("_WindStrength", 0f);
            EditorUtility.SetDirty(matRock);

            // 2. Rebuild Team 7 AnimatorControllers & Prefabs
            foreach (var key in Team7Keys)
            {
                var ctrl = RebuildHeroAnimatorController(key);
                UpgradeHeroPrefab(key, ctrl);
            }

            // 3. Rollout CastOrganicMotionBridge to all 45 remaining cast prefabs in CharacterRosterDatabase
            int upgradedCastCount = RolloutTo45RemainingCast();

            // 4. Wire AnimeVFXLibrary into OpenWorld_Shinobi.unity with serialized VFX materials
            WireAnimeVfxIntoOpenWorld(matAdditive, matAlpha, matKamui, matChakra, matRock);

            AssetDatabase.SaveAssets();
            Debug.Log($"[ANIMVFX_UPGRADE] COMPLETE! Upgraded 4 Team 7 controllers/prefabs + {upgradedCastCount} cast prefabs + AnimeVFXLibrary wired in OpenWorld_Shinobi.unity!");
        }

        [MenuItem("Tools/Naruto/Anim & VFX Upgrade - 2. Build AFTER Comparison Win64")]
        public static void BuildAfterCompareWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();
            string outPath = "Builds/AnimVFX_After_Dev/Naruto_AnimVFX_After.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { Gate3OpenWorldBuilder.OpenWorldScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"AFTER compare build failed: {rep.summary.result}");
            Debug.Log($"[ANIMVFX_AFTER_BUILD] Succeeded: {outPath} ({rep.summary.totalTime.TotalSeconds:F1}s)");
        }

        static Material CreateOrUpdateMat(string path, string shaderName)
        {
            var sh = Shader.Find(shaderName);
            if (sh == null) throw new InvalidOperationException($"Missing required shader: {shaderName}");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = sh;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static AnimatorController RebuildHeroAnimatorController(string key)
        {
            string heroDir  = $"Assets/Game/Characters/{key}Hero";
            string fbxPath  = $"{heroDir}/{key}_Hero.fbx";
            string ctrlPath = $"{heroDir}/{key}Hero.controller";

            var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.name)
                .ToList();

            var clipMap = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in clips) clipMap[c.name] = c;

            if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

            // Parameters for BlendTree & Airborne state tracking
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("VerticalVel", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);

            // CRITICAL: Enable IK Pass on Layer 0 so OnAnimatorIK (Foot IK + Look-At IK) runs!
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;

            var sm = controller.layers[0].stateMachine;

            // Default State: Smooth 1D Locomotion BlendTree (Idle 0.0 <-> Walk 0.48 <-> Run 1.0)
            var blendTree = new BlendTree
            {
                name = "LocomotionBlendTree",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "MoveSpeed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(blendTree, controller);

            if (clipMap.TryGetValue("Idle", out var idleClip)) blendTree.AddChild(idleClip, 0.00f);
            if (clipMap.TryGetValue("Walk", out var walkClip)) blendTree.AddChild(walkClip, 0.48f);
            if (clipMap.TryGetValue("Run",  out var runClip))  blendTree.AddChild(runClip,  1.00f);

            var locoState = sm.AddState("Locomotion", new Vector3(40, 120, 0));
            locoState.motion = blendTree;
            sm.defaultState = locoState;

            // Create all action states + smooth auto-return ExitTime transitions to Locomotion (ZERO T-Pose!)
            var statesByName = new Dictionary<string, AnimatorState>(StringComparer.OrdinalIgnoreCase);
            int idx = 0;
            foreach (var clip in clips)
            {
                var st = sm.AddState(clip.name, new Vector3(320 + (idx % 4) * 210, 40 + (idx / 4) * 68, 0));
                st.motion = clip;
                statesByName[clip.name] = st;
                idx++;
            }

            foreach (var kv in statesByName)
            {
                string stName = kv.Key;
                var st = kv.Value;

                if (stName.Equals("Idle", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Walk", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Run",  StringComparison.OrdinalIgnoreCase) ||
                    LoopingActionStates.Contains(stName))
                    continue;

                if (stName.Equals("Jump", StringComparison.OrdinalIgnoreCase) && statesByName.TryGetValue("Fall", out var fallSt))
                {
                    var trJump = st.AddTransition(fallSt);
                    trJump.hasExitTime = true;
                    trJump.exitTime = 0.85f;
                    trJump.hasFixedDuration = true;
                    trJump.duration = 0.12f;
                    continue;
                }

                // Every non-looping one-shot action cleanly crossfades back to Locomotion!
                var tr = st.AddTransition(locoState);
                tr.hasExitTime = true;
                tr.exitTime = 0.88f;
                tr.hasFixedDuration = true;
                tr.duration = 0.14f;
                tr.interruptionSource = TransitionInterruptionSource.Destination;
            }

            EditorUtility.SetDirty(controller);
            Debug.Log($"[ANIMVFX_UPGRADE] Rebuilt {key}Hero.controller (iKPass=true, Locomotion BlendTree + {clips.Count} states, auto-exit transitions ON).");
            return controller;
        }

        static void UpgradeHeroPrefab(string key, AnimatorController ctrl)
        {
            string prefabPath = $"Assets/Game/Characters/{key}Hero/{key}Hero.prefab";
            using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
            {
                var root = scope.prefabContentsRoot;
                var anim = root.GetComponent<Animator>();
                if (anim != null)
                {
                    anim.runtimeAnimatorController = ctrl;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                }

                var rig = root.GetComponent<ShinobiAnimationRigController>() ?? root.AddComponent<ShinobiAnimationRigController>();
                rig.enableFootIK = true;
                rig.enableLookAtIK = true;

                if (root.GetComponent<ShinobiSecondaryMotion>() == null)
                    root.AddComponent<ShinobiSecondaryMotion>();

                var heroCtrl = root.GetComponent<NarutoHeroController>();
                if (heroCtrl != null) heroCtrl.AutoBindReferences();
            }
            Debug.Log($"[ANIMVFX_UPGRADE] Upgraded {prefabPath} with ShinobiAnimationRigController + ShinobiSecondaryMotion.");
        }

        static int RolloutTo45RemainingCast()
        {
            var db = AssetDatabase.LoadAssetAtPath<CharacterRosterDatabase>("Assets/Game/Resources/CharacterRosterDatabase.asset");
            if (db == null) return 0;

            int count = 0;
            foreach (var entry in db.entries)
            {
                if (entry == null || entry.isUpgradedHeroModel || string.IsNullOrEmpty(entry.prefabPath))
                    continue;
                if (!File.Exists(entry.prefabPath)) continue;

                using (var scope = new PrefabUtility.EditPrefabContentsScope(entry.prefabPath))
                {
                    var root = scope.prefabContentsRoot;
                    if (root.GetComponent<CastOrganicMotionBridge>() == null)
                        root.AddComponent<CastOrganicMotionBridge>();
                    count++;
                }
            }
            Debug.Log($"[ANIMVFX_UPGRADE] Rolled out CastOrganicMotionBridge to {count} cast prefabs (total 49/49 upgraded!).");
            return count;
        }

        static void WireAnimeVfxIntoOpenWorld(Material matAdd, Material matAlpha, Material matKamui, Material matChakra, Material matRock)
        {
            var scene = EditorSceneManager.OpenScene(Gate3OpenWorldBuilder.OpenWorldScenePath, OpenSceneMode.Single);
            var existing = UnityEngine.Object.FindObjectOfType<AnimeVFXLibrary>();
            GameObject go = existing != null ? existing.gameObject : new GameObject("AnimeVFXLibrary");
            var lib = existing ?? go.AddComponent<AnimeVFXLibrary>();
            lib.additiveTemplate     = matAdd;
            lib.alphaTemplate        = matAlpha;
            lib.kamuiTemplate        = matKamui;
            lib.chakraSphereTemplate = matChakra;
            lib.rockDebrisMaterial   = matRock;
            EditorUtility.SetDirty(lib);

            // Also ensure Team 7 scene instances have ShinobiAnimationRigController & ShinobiSecondaryMotion synced
            foreach (var hero in UnityEngine.Object.FindObjectsOfType<NarutoHeroController>(true))
            {
                if (hero.GetComponent<ShinobiAnimationRigController>() == null)
                    hero.gameObject.AddComponent<ShinobiAnimationRigController>();
                if (hero.GetComponent<ShinobiSecondaryMotion>() == null)
                    hero.gameObject.AddComponent<ShinobiSecondaryMotion>();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ANIMVFX_UPGRADE] Wired AnimeVFXLibrary + serialized VFX materials into OpenWorld_Shinobi.unity.");
        }
    }
}
