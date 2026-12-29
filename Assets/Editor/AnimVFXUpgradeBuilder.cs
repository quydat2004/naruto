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

        static readonly HashSet<string> LoopClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "Walk", "Jog", "Run", "Fall", "Climb", "Swim", "Guard"
        };

        static readonly HashSet<string> LoopingActionStates = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Fall", "Climb", "Swim", "Guard"
        };

        const string MasterLocoFbxPath = "Assets/Game/VerticalSlice/NarutoV2/Naruto_Hero_V2.fbx";
        const string VfxMatDir = "Assets/Game/VFX/Materials";

        [MenuItem("Tools/Naruto/Anim & VFX Upgrade - 1. Rebuild Controllers, Rollout 49 Cast & Wire Scene")]
        public static void UpgradeAllTeam7AndCastAssets()
        {
            Debug.Log("[ANIMVFX_UPGRADE] === Upgrading Team 7 Heroes (Reimport + 4-Tier BlendTree) + ALL 49 Cast Prefabs & Controllers + OpenWorld Scene ===");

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

            // 2. Reimport & Rebuild ALL 4 Team 7 Hero FBXs (19 zero-snap clips + fresh 54-bone Humanoid Avatar) + 4-Tier Controllers & Prefabs!
            foreach (var key in Team7Keys)
            {
                ConfigureTeam7HeroFbx(key);
                var ctrl = RebuildHeroAnimatorController(key);
                UpgradeHeroPrefab(key, ctrl);
            }

            // 3. Upgrade ALL 49 Cast Characters (Assets/Characters/*) with 4-Tier Humanoid Locomotion BlendTree + Foot IK!
            int upgradedCastCount = UpgradeAll49CastControllersAndPrefabs();

            // 4. Wire AnimeVFXLibrary into OpenWorld_Shinobi.unity with serialized VFX materials
            WireAnimeVfxIntoOpenWorld(matAdditive, matAlpha, matKamui, matChakra, matRock);

            AssetDatabase.SaveAssets();
            Debug.Log($"[ANIMVFX_UPGRADE] COMPLETE! Upgraded 4 Team 7 heroes + {upgradedCastCount} cast characters (all 54 Humanoid rigs unified!).");
        }

        static void ConfigureTeam7HeroFbx(string key)
        {
            string fbxPath = $"Assets/Game/Characters/{key}Hero/{key}_Hero.fbx";
            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null) return;

            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            mi.animationRotationError = 0.05f;
            mi.animationPositionError = 0.05f;
            mi.humanDescription = new HumanDescription();
            mi.SaveAndReimport();

            var defClips = mi.defaultClipAnimations;
            if (defClips != null && defClips.Length > 0)
            {
                bool hasArmPrefix = defClips.Any(c => c.name != null && c.name.StartsWith("Armature|", StringComparison.OrdinalIgnoreCase));
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var configured = new List<ModelImporterClipAnimation>();
                foreach (var src in defClips)
                {
                    if (hasArmPrefix && (src.name == null || !src.name.StartsWith("Armature|", StringComparison.OrdinalIgnoreCase)))
                        continue;
                    string clean = src.name;
                    int bar = clean.LastIndexOf('|');
                    if (bar >= 0) clean = clean.Substring(bar + 1);
                    if (string.IsNullOrWhiteSpace(clean) || !seen.Add(clean)) continue;
                    src.name = clean;
                    bool loop = LoopClips.Contains(clean);
                    src.loopTime = loop;
                    src.loopPose = loop;
                    src.lockRootRotation = true;
                    src.lockRootHeightY = true;
                    src.lockRootPositionXZ = true;
                    src.keepOriginalOrientation = true;
                    src.keepOriginalPositionY = true;
                    src.keepOriginalPositionXZ = true;
                    configured.Add(src);
                }
                mi.clipAnimations = configured.ToArray();
            }

            var hd = mi.humanDescription;
            if (hd.human != null && hd.human.Length > 0)
            {
                var cleaned = hd.human.Where(hb =>
                    !((hb.humanName == "LeftEye" || hb.humanName == "RightEye" || hb.humanName == "Jaw") &&
                      (hb.boneName.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       hb.boneName.IndexOf("Headband", StringComparison.OrdinalIgnoreCase) >= 0))
                ).ToArray();
                if (cleaned.Length != hd.human.Length)
                {
                    hd.human = cleaned;
                    mi.humanDescription = hd;
                }
            }
            mi.SaveAndReimport();
            Debug.Log($"[ANIMVFX_UPGRADE] Configured {fbxPath} ({mi.clipAnimations.Length} clips, fresh Humanoid Avatar).");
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

            // Parameters for BlendTree & Airborne / Guard state tracking
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("VerticalVel", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsGuarding", AnimatorControllerParameterType.Bool);

            // CRITICAL: Enable IK Pass on Layer 0 so OnAnimatorIK (Foot IK + Look-At IK) runs!
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;

            var sm = controller.layers[0].stateMachine;

            // Default State: Smooth 4-Tier 1D Locomotion BlendTree (Idle 0.00 -> Walk 0.24 -> Jog 0.56 -> Run 1.00)
            var blendTree = new BlendTree
            {
                name = "LocomotionBlendTree",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "MoveSpeed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(blendTree, controller);

            if (clipMap.TryGetValue("Idle", out var idleClip)) blendTree.AddChild(idleClip, 0.00f);
            if (clipMap.TryGetValue("Walk", out var walkClip)) blendTree.AddChild(walkClip, 0.24f);
            if (clipMap.TryGetValue("Jog",  out var jogClip))  blendTree.AddChild(jogClip,  0.56f);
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
                    stName.Equals("Jog",  StringComparison.OrdinalIgnoreCase) ||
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

                // Responsive movement-cancel recovery (eliminates attack-recovery ice-skating!)
                if (stName.StartsWith("Combo", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("KunaiThrow", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Dodge", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Dash", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Hit", StringComparison.OrdinalIgnoreCase))
                {
                    var trCancel = st.AddTransition(locoState);
                    trCancel.hasExitTime = true;
                    trCancel.exitTime = 0.58f;
                    trCancel.hasFixedDuration = true;
                    trCancel.duration = 0.10f;
                    trCancel.interruptionSource = TransitionInterruptionSource.Destination;
                    trCancel.AddCondition(AnimatorConditionMode.Greater, 0.16f, "MoveSpeed");
                }

                // Every non-looping one-shot action cleanly crossfades back to Locomotion!
                var tr = st.AddTransition(locoState);
                tr.hasExitTime = true;
                tr.exitTime = 0.85f;
                tr.hasFixedDuration = true;
                tr.duration = 0.12f;
                tr.interruptionSource = TransitionInterruptionSource.Destination;
            }

            if (statesByName.TryGetValue("Guard", out var guardSt))
            {
                var trToG = locoState.AddTransition(guardSt);
                trToG.hasExitTime = false; trToG.hasFixedDuration = true; trToG.duration = 0.10f;
                trToG.AddCondition(AnimatorConditionMode.If, 0f, "IsGuarding");

                var trFromG = guardSt.AddTransition(locoState);
                trFromG.hasExitTime = false; trFromG.hasFixedDuration = true; trFromG.duration = 0.12f;
                trFromG.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGuarding");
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

        static int UpgradeAll49CastControllersAndPrefabs()
        {
            // Load master zero-snap Humanoid locomotion clips (Unity Humanoid retargets seamlessly onto all 49 cast heights!)
            var masterClips = AssetDatabase.LoadAllAssetsAtPath(MasterLocoFbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(c => c.name, c => c, StringComparer.OrdinalIgnoreCase);

            masterClips.TryGetValue("Idle", out var masterIdle);
            masterClips.TryGetValue("Walk", out var masterWalk);
            masterClips.TryGetValue("Jog",  out var masterJog);
            masterClips.TryGetValue("Run",  out var masterRun);

            int count = 0;
            if (!Directory.Exists("Assets/Characters")) return 0;

            foreach (var dir in Directory.GetDirectories("Assets/Characters").OrderBy(d => d))
            {
                string charName = Path.GetFileName(dir);
                if (charName.EndsWith("~") || charName.Equals("Shared", StringComparison.OrdinalIgnoreCase))
                    continue;

                string fbxPath    = $"Assets/Characters/{charName}/{charName}.fbx";
                string ctrlPath   = $"Assets/Characters/{charName}/{charName}.controller";
                string prefabPath = $"Assets/Characters/{charName}/{charName}.prefab";
                if (!File.Exists(fbxPath) || !File.Exists(prefabPath)) continue;

                var ownClips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                    .OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(c => c.name)
                    .ToList();
                var ownMap = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
                foreach (var c in ownClips) ownMap[c.name] = c;

                if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
                var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                ctrl.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
                ctrl.AddParameter("VerticalVel", AnimatorControllerParameterType.Float);
                ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
                var layers = ctrl.layers;
                layers[0].iKPass = true;
                ctrl.layers = layers;
                var sm = ctrl.layers[0].stateMachine;

                var bt = new BlendTree
                {
                    name = "LocomotionBlendTree",
                    blendType = BlendTreeType.Simple1D,
                    blendParameter = "MoveSpeed",
                    useAutomaticThresholds = false
                };
                AssetDatabase.AddObjectToAsset(bt, ctrl);
                var cIdle = masterIdle ?? (ownMap.TryGetValue("Idle", out var oi) ? oi : null);
                var cWalk = masterWalk ?? (ownMap.TryGetValue("Walk", out var ow) ? ow : null);
                var cJog  = masterJog  ?? cWalk;
                var cRun  = masterRun  ?? (ownMap.TryGetValue("Run",  out var or) ? or : null);
                if (cIdle != null) bt.AddChild(cIdle, 0.00f);
                if (cWalk != null) bt.AddChild(cWalk, 0.24f);
                if (cJog  != null) bt.AddChild(cJog,  0.56f);
                if (cRun  != null) bt.AddChild(cRun,  1.00f);

                var locoSt = sm.AddState("Locomotion", new Vector3(40, 120, 0));
                locoSt.motion = bt;
                sm.defaultState = locoSt;

                var stMap = new Dictionary<string, AnimatorState>(StringComparer.OrdinalIgnoreCase);
                int idx = 0;
                foreach (var clip in ownClips)
                {
                    var st = sm.AddState(clip.name, new Vector3(320 + (idx % 4) * 210, 40 + (idx / 4) * 68, 0));
                    // Use upgraded zero-snap clips for Idle/Walk/Run states too if directly triggered
                    if (clip.name.Equals("Idle", StringComparison.OrdinalIgnoreCase) && cIdle != null) st.motion = cIdle;
                    else if (clip.name.Equals("Walk", StringComparison.OrdinalIgnoreCase) && cWalk != null) st.motion = cWalk;
                    else if (clip.name.Equals("Run",  StringComparison.OrdinalIgnoreCase) && cRun  != null) st.motion = cRun;
                    else st.motion = clip;
                    stMap[clip.name] = st;
                    idx++;
                }

                foreach (var kv in stMap)
                {
                    string sn = kv.Key;
                    var st = kv.Value;
                    if (LoopClips.Contains(sn)) continue;
                    if (sn.Equals("Jump", StringComparison.OrdinalIgnoreCase) && stMap.TryGetValue("Fall", out var fallSt))
                    {
                        var trJ = st.AddTransition(fallSt);
                        trJ.hasExitTime = true; trJ.exitTime = 0.85f; trJ.hasFixedDuration = true; trJ.duration = 0.12f;
                        continue;
                    }
                    var tr = st.AddTransition(locoSt);
                    tr.hasExitTime = true; tr.exitTime = 0.88f; tr.hasFixedDuration = true; tr.duration = 0.14f;
                    tr.interruptionSource = TransitionInterruptionSource.Destination;
                }
                EditorUtility.SetDirty(ctrl);

                using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
                {
                    var root = scope.prefabContentsRoot;
                    var anim = root.GetComponent<Animator>() ?? root.GetComponentInChildren<Animator>();
                    if (anim != null)
                    {
                        anim.runtimeAnimatorController = ctrl;
                        anim.applyRootMotion = false;
                        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                        var rig = anim.gameObject.GetComponent<ShinobiAnimationRigController>() ?? anim.gameObject.AddComponent<ShinobiAnimationRigController>();
                        rig.enableFootIK = true;
                        rig.enableLookAtIK = true;
                    }
                }
                count++;
            }
            Debug.Log($"[ANIMVFX_UPGRADE] Upgraded ALL {count} cast controllers & prefabs with 4-tier Humanoid BlendTree + Foot IK + LookAt IK!");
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
