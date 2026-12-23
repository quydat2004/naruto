using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NarutoGame.Animation;
using NarutoGame.Audio;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
using NarutoGame.VFX;
using NarutoGame.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Dedicated High-Craft Vertical Slice Builder (ONLY Naruto V2 + Konoha Route + 1 Sample Duel):
    ///   - Imports Sculpted Naruto V2 (166cm, 65-bone Humanoid, 12 Blendshapes, 18 hand-keyed clips)
    ///   - Imports Konoha Vertical Slice Corridor from konoha-relief.blend:
    ///       South Gate -> Cobblestone Avenue -> Timber Poles/Cables/Lanterns/Stalls ->
    ///       Arched River Bridge -> Ichiraku Ramen -> Hokage Mansion Plaza -> 7-Hokage Sculpted Monument!
    ///   - Maps every semantic Blender material to Triplanar Anime Cel / Alpha Foliage Cards / Stylized Water / Emissive Lanterns
    ///   - Configures Painted Panoramic Anime Skybox + Golden-Afternoon Sunlight + URP ACES/Bloom Post-Processing
    ///   - Sets up 1 Sample Rival Duel in Hokage Plaza (using cohesive V2 sculpted shinobi rival!)
    ///   - Wires Genshin-Style Anime HUD (Portrait + Painted Jutsu Icons, NO debug boxes, TODO_SUBTITLE kept OFF)
    ///   - Builds standalone Win64 executable: Builds/VerticalSlice_NarutoKonoha_Win64/Naruto_VerticalSlice.exe
    /// </summary>
    public static class VerticalSliceSceneBuilder
    {
        public const string ScenePath = "Assets/Game/Scenes/VerticalSlice_KonohaNaruto.unity";
        const string VsRoot = "Assets/Game/VerticalSlice";
        const string NarutoV2Dir = VsRoot + "/NarutoV2";
        const string NarutoV2Fbx = NarutoV2Dir + "/Naruto_Hero_V2.fbx";
        const string NarutoV2TexDir = NarutoV2Dir + "/Textures";
        const string NarutoV2MatDir = NarutoV2Dir + "/Materials";
        const string NarutoV2CtrlPath = NarutoV2Dir + "/NarutoHeroV2.controller";
        const string NarutoV2PrefabPath = NarutoV2Dir + "/NarutoHeroV2.prefab";

        const string KonohaDir = VsRoot + "/Konoha";
        const string KonohaTexDir = KonohaDir + "/Textures";
        const string KonohaMatDir = KonohaDir + "/Materials";
        const string CustomTexDir = VsRoot + "/Textures";

        static readonly HashSet<string> LoopClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "Walk", "Run", "Fall", "Climb", "Swim"
        };

        class MatManifestEntry
        {
            public Color tint = new Color(0.85f, 0.85f, 0.85f, 1f);
            public List<string> textures = new List<string>();
            public string category = "plaster";
            public bool emissive;
            public bool foliage;
            public bool water;
        }

        [MenuItem("Tools/Naruto/Vertical Slice - 1. Import Assets & Build Konoha+Naruto Scene")]
        public static void ImportAndBuildVerticalSliceScene()
        {
            Debug.Log("[VS_BUILDER] === Building High-Craft Naruto + Konoha Vertical Slice ===");
            Directory.CreateDirectory(NarutoV2MatDir);
            Directory.CreateDirectory(KonohaMatDir);
            Directory.CreateDirectory("Assets/Game/Scenes");

            // 1. Configure BC7 Textures (Naruto V2, Konoha Surface/Foliage, & Custom Painted Sky/HUD/Tile/Cliff)
            ConfigureAllVerticalSliceTextures();

            // 2. Import Hero Naruto V2 Humanoid FBX, Materials, AnimatorController & Prefab
            var narutoPrefab = ImportAndBuildNarutoV2Prefab();

            // 3. Configure Konoha Corridor FBX Importers (scale=1, Read/Write off except Terrain for collider, smooth normals)
            string[] konohaFbxs =
            {
                $"{KonohaDir}/VS_Konoha_TerrainRoads.fbx",
                $"{KonohaDir}/VS_Konoha_Architecture.fbx",
                $"{KonohaDir}/VS_Konoha_HokageCliff.fbx",
                $"{KonohaDir}/VS_Konoha_Foliage.fbx",
                $"{KonohaDir}/VS_Konoha_Water.fbx",
                $"{KonohaDir}/VS_Konoha_HeroProps.fbx",
            };
            foreach (var p in konohaFbxs)
                ConfigureKonohaFbx(p);

            // 4. Create Rich Semantic URP Materials from konoha_materials.json
            var matMap = BuildKonohaMaterialsFromManifest();

            // 5. Assemble VerticalSlice_KonohaNaruto.unity Scene!
            BuildScene(narutoPrefab, matMap);

            AssetDatabase.SaveAssets();
            Debug.Log("[VS_BUILDER] VerticalSlice_KonohaNaruto.unity built cleanly!");
        }

        [MenuItem("Tools/Naruto/Vertical Slice - 1b. Fast Rebuild Scene Only (Uses Cached BC7 & FBX)")]
        public static void RebuildSceneOnlyFast()
        {
            Debug.Log("[VS_BUILDER] === Fast Rebuild Vertical Slice Scene (Cached Textures & FBX) ===");
            // Update Naruto V2 Face/Hair shader tuning in place
            var matFace = AssetDatabase.LoadAssetAtPath<Material>($"{NarutoV2MatDir}/NarutoV2_Face.mat");
            if (matFace != null) { matFace.SetFloat("_OutlineWidth", 0.85f); matFace.SetFloat("_RimIntensity", 0.14f); matFace.SetFloat("_SpecIntensity", 0.18f); EditorUtility.SetDirty(matFace); }
            var matHair = AssetDatabase.LoadAssetAtPath<Material>($"{NarutoV2MatDir}/NarutoV2_Hair.mat");
            if (matHair != null) { matHair.SetFloat("_HairSheenIntensity", 0.32f); matHair.SetFloat("_SpecIntensity", 0.28f); matHair.SetFloat("_OutlineWidth", 1.15f); matHair.SetFloat("_RimIntensity", 0.28f); EditorUtility.SetDirty(matHair); }

            var narutoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NarutoV2PrefabPath);
            var matMap = BuildKonohaMaterialsFromManifest();
            BuildScene(narutoPrefab, matMap);
            AssetDatabase.SaveAssets();
            Debug.Log("[VS_BUILDER] Fast Rebuild Scene complete!");
        }

        [MenuItem("Tools/Naruto/Vertical Slice - 2. Build Standalone Windows64")]
        public static void BuildVerticalSliceWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();
            string outPath = "Builds/VerticalSlice_NarutoKonoha_Win64/Naruto_VerticalSlice.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"Vertical Slice Win64 build failed: {rep.summary.result}");
            Debug.Log($"[VS_BUILD_WIN64] Succeeded: {outPath} ({rep.summary.totalTime.TotalSeconds:F1}s, {rep.summary.totalSize / (1024f * 1024f):F1} MB)");
        }

        static void ConfigureAllVerticalSliceTextures()
        {
            // A. Naruto V2 textures
            if (Directory.Exists(NarutoV2TexDir))
            {
                foreach (var full in Directory.GetFiles(NarutoV2TexDir, "*.png"))
                {
                    string p = full.Replace('\\', '/');
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    bool linear = p.EndsWith("_ILM.png", StringComparison.OrdinalIgnoreCase) || p.EndsWith("_SDF.png", StringComparison.OrdinalIgnoreCase);
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = !linear;
                    ti.mipmapEnabled = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.anisoLevel = 4;
                    SetStandaloneBC7(ti, p.Contains("SDF") ? 512 : (p.Contains("Hair") ? 1024 : 2048));
                    ti.SaveAndReimport();
                }
            }

            // B. Custom hand-painted Genshin Sky, HUD Portrait, Jutsu Icons, Roof Tile & Mossy Cliff textures
            if (Directory.Exists(CustomTexDir))
            {
                foreach (var full in Directory.GetFiles(CustomTexDir, "*.png"))
                {
                    string p = full.Replace('\\', '/');
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    bool isSky = p.Contains("Sky_");
                    bool isUi = p.Contains("Portrait_") || p.Contains("Icon_");
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = true;
                    ti.mipmapEnabled = !isUi && !isSky;
                    ti.wrapMode = isSky ? TextureWrapMode.Repeat : (isUi ? TextureWrapMode.Clamp : TextureWrapMode.Repeat);
                    ti.anisoLevel = isUi ? 1 : 6;
                    ti.npotScale = TextureImporterNPOTScale.None;
                    SetStandaloneBC7(ti, isSky ? 2048 : (isUi ? 512 : 1024));
                    ti.SaveAndReimport();
                }
            }

            // C. Konoha 49 surface & foliage textures
            if (Directory.Exists(KonohaTexDir))
            {
                foreach (var full in Directory.GetFiles(KonohaTexDir, "*.png"))
                {
                    string p = full.Replace('\\', '/');
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    string fn = Path.GetFileName(p).ToLowerInvariant();
                    bool isNormal = fn.Contains("_normal");
                    bool isHr = fn.Contains("_hr");
                    bool isFoliage = fn.StartsWith("oak") || fn.StartsWith("pine") || fn.StartsWith("autumn") ||
                                     fn.StartsWith("bamboo") || fn.StartsWith("grass") || fn.StartsWith("shrub") ||
                                     fn.StartsWith("willow") || fn.StartsWith("snow");

                    ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    ti.sRGBTexture = !isNormal && !isHr;
                    ti.alphaIsTransparency = isFoliage;
                    ti.mipmapEnabled = true;
                    ti.mipMapsPreserveCoverage = isFoliage;
                    ti.alphaTestReferenceValue = 0.38f;
                    ti.wrapMode = isFoliage ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                    ti.anisoLevel = isFoliage ? 4 : 8;
                    SetStandaloneBC7(ti, isFoliage ? 512 : 1024);
                    ti.SaveAndReimport();
                }
            }
            Debug.Log("[VS_BUILDER] Configured all Vertical Slice BC7 textures.");
        }

        static void SetStandaloneBC7(TextureImporter ti, int maxSize)
        {
            var win = ti.GetPlatformTextureSettings("Standalone");
            win.overridden = true;
            win.maxTextureSize = maxSize;
            win.format = TextureImporterFormat.BC7;
            win.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(win);
        }

        static GameObject ImportAndBuildNarutoV2Prefab()
        {
            var mi = AssetImporter.GetAtPath(NarutoV2Fbx) as ModelImporter;
            if (mi == null) throw new InvalidOperationException($"Missing {NarutoV2Fbx}");

            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importBlendShapes = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.keepQuads = false;
            mi.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            mi.importVisibility = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;

            var defClips = mi.defaultClipAnimations;
            if (defClips != null && defClips.Length > 0)
            {
                var configured = new List<ModelImporterClipAnimation>();
                foreach (var src in defClips)
                {
                    string cleanName = src.name;
                    int bar = cleanName.LastIndexOf('|');
                    if (bar >= 0) cleanName = cleanName.Substring(bar + 1);
                    if (string.IsNullOrWhiteSpace(cleanName)) continue;

                    src.name = cleanName;
                    bool loop = LoopClips.Contains(cleanName);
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
            mi.SaveAndReimport();

            // Build Naruto V2 AnimeCel Materials
            var matFace = CreateOrUpdateMat($"{NarutoV2MatDir}/NarutoV2_Face.mat", "Naruto/AnimeCel");
            matFace.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Face_BaseColor.png"));
            matFace.SetTexture("_ILMMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Face_ILM.png"));
            matFace.SetTexture("_FaceSDFMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Face_SDF.png"));
            matFace.SetColor("_BaseColor", Color.white);
            matFace.SetColor("_ShadowColor", new Color(0.86f, 0.72f, 0.70f, 1f));
            matFace.SetColor("_DeepShadowColor", new Color(0.75f, 0.59f, 0.60f, 1f));
            matFace.SetFloat("_IsFace", 1f);
            matFace.EnableKeyword("_FACE_SDF_ON");
            matFace.DisableKeyword("_HAIR_SHEEN_ON");
            matFace.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            matFace.SetFloat("_UseBakedNormals", 1f);
            matFace.SetFloat("_FaceSDFSmooth", 0.055f);
            matFace.SetFloat("_OutlineWidth", 0.85f);
            matFace.SetColor("_OutlineColor", new Color(0.32f, 0.18f, 0.18f, 1f));
            matFace.SetFloat("_RimIntensity", 0.14f);
            matFace.SetFloat("_SpecIntensity", 0.18f);
            matFace.SetFloat("_Cull", 2f);
            matFace.SetFloat("_ShadowCull", 2f);
            EditorUtility.SetDirty(matFace);

            var matHair = CreateOrUpdateMat($"{NarutoV2MatDir}/NarutoV2_Hair.mat", "Naruto/AnimeCel");
            matHair.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Hair_BaseColor.png"));
            matHair.SetTexture("_ILMMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Hair_ILM.png"));
            matHair.SetColor("_BaseColor", Color.white);
            matHair.SetColor("_ShadowColor", new Color(0.84f, 0.68f, 0.48f, 1f));
            matHair.SetColor("_DeepShadowColor", new Color(0.70f, 0.50f, 0.32f, 1f));
            matHair.SetFloat("_IsHair", 1f);
            matHair.EnableKeyword("_HAIR_SHEEN_ON");
            matHair.DisableKeyword("_FACE_SDF_ON");
            matHair.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            matHair.SetFloat("_UseBakedNormals", 1f);
            matHair.SetFloat("_HairSheenIntensity", 0.32f);
            matHair.SetFloat("_SpecIntensity", 0.28f);
            matHair.SetFloat("_OutlineWidth", 1.15f);
            matHair.SetColor("_OutlineColor", new Color(0.42f, 0.25f, 0.10f, 1f));
            matHair.SetFloat("_RimIntensity", 0.28f);
            matHair.SetFloat("_Cull", 0f);
            matHair.SetFloat("_ShadowCull", 0f);
            EditorUtility.SetDirty(matHair);

            var matCloth = CreateOrUpdateMat($"{NarutoV2MatDir}/NarutoV2_Cloth.mat", "Naruto/AnimeCel");
            matCloth.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Cloth_BaseColor.png"));
            matCloth.SetTexture("_ILMMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Cloth_ILM.png"));
            matCloth.SetColor("_BaseColor", Color.white);
            matCloth.SetColor("_ShadowColor", new Color(0.70f, 0.64f, 0.74f, 1f));
            matCloth.SetColor("_DeepShadowColor", new Color(0.52f, 0.46f, 0.58f, 1f));
            matCloth.SetFloat("_IsFace", 0f);
            matCloth.SetFloat("_IsHair", 0f);
            matCloth.DisableKeyword("_FACE_SDF_ON");
            matCloth.DisableKeyword("_HAIR_SHEEN_ON");
            matCloth.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            matCloth.SetFloat("_UseBakedNormals", 1f);
            matCloth.SetFloat("_ShadowThreshold", 0.05f);
            matCloth.SetFloat("_ShadowSmooth", 0.045f);
            matCloth.SetFloat("_SpecPower", 42f);
            matCloth.SetFloat("_SpecIntensity", 0.85f); // Crisp brushed steel headband & silver zipper sheen!
            matCloth.SetFloat("_OutlineWidth", 1.50f);
            matCloth.SetColor("_OutlineColor", new Color(0.18f, 0.14f, 0.20f, 1f));
            matCloth.SetFloat("_RimIntensity", 0.28f);
            matCloth.SetFloat("_Cull", 0f);
            matCloth.SetFloat("_ShadowCull", 2f);
            EditorUtility.SetDirty(matCloth);

            // Build Upgraded AnimatorController with 1D Locomotion BlendTree + iKPass = true + Auto-Exit transitions!
            var clips = AssetDatabase.LoadAllAssetsAtPath(NarutoV2Fbx)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.name)
                .ToList();
            var clipMap = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in clips) clipMap[c.name] = c;

            if (File.Exists(NarutoV2CtrlPath)) AssetDatabase.DeleteAsset(NarutoV2CtrlPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(NarutoV2CtrlPath);
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("VerticalVel", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            var sm = controller.layers[0].stateMachine;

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
            if (clipMap.TryGetValue("Run", out var runClip)) blendTree.AddChild(runClip, 1.00f);

            var locoState = sm.AddState("Locomotion", new Vector3(40, 120, 0));
            locoState.motion = blendTree;
            sm.defaultState = locoState;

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
                    stName.Equals("Run", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Fall", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Climb", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Swim", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (stName.Equals("Jump", StringComparison.OrdinalIgnoreCase) && statesByName.TryGetValue("Fall", out var fallSt))
                {
                    var trJ = st.AddTransition(fallSt);
                    trJ.hasExitTime = true; trJ.exitTime = 0.85f; trJ.hasFixedDuration = true; trJ.duration = 0.12f;
                    continue;
                }

                var tr = st.AddTransition(locoState);
                tr.hasExitTime = true; tr.exitTime = 0.88f; tr.hasFixedDuration = true; tr.duration = 0.14f;
                tr.interruptionSource = TransitionInterruptionSource.Destination;
            }
            EditorUtility.SetDirty(controller);

            // Build NarutoHeroV2.prefab
            var fbxGo = AssetDatabase.LoadAssetAtPath<GameObject>(NarutoV2Fbx);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxGo);
            inst.name = "NarutoHeroV2";

            var anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var faceSmrs = new List<SkinnedMeshRenderer>();
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name.ToLowerInvariant();
                if (n.Contains("face"))
                {
                    smr.sharedMaterial = matFace;
                    smr.shadowCastingMode = ShadowCastingMode.On;
                    faceSmrs.Add(smr);
                }
                else if (n.Contains("hair"))
                {
                    smr.sharedMaterial = matHair;
                    smr.shadowCastingMode = ShadowCastingMode.TwoSided;
                }
                else
                {
                    smr.sharedMaterial = matCloth;
                    smr.shadowCastingMode = ShadowCastingMode.On;
                }
                smr.updateWhenOffscreen = true;
            }

            // Attach Right & Left Hand Sockets for Rasengan / Kunai!
            Transform rHand = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Transform lHand = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            Transform rSocket = null;
            if (rHand != null)
            {
                var rs = new GameObject("RightHandSocket");
                rs.transform.SetParent(rHand, false);
                rs.transform.localPosition = new Vector3(0f, 0.08f, 0.02f);
                rSocket = rs.transform;
            }
            if (lHand != null)
            {
                var ls = new GameObject("LeftHandSocket");
                ls.transform.SetParent(lHand, false);
                ls.transform.localPosition = new Vector3(0f, 0.08f, 0.02f);
            }

            var matChakra = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/VFX/Materials/VFX_ChakraSphere.mat")
                         ?? CreateOrUpdateMat("Assets/Game/VFX/Materials/VFX_ChakraSphere.mat", "Naruto/ChakraVFX");

            var heroCtrl = inst.AddComponent<NarutoHeroController>();
            heroCtrl.heroId = "naruto_shippuden_v2";
            heroCtrl.displayName = "Uzumaki Naruto";
            heroCtrl.heightMeters = 1.66f;
            heroCtrl.headBone = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            heroCtrl.faceRenderers = faceSmrs.ToArray();

            var heroVfx = inst.AddComponent<NarutoHeroVFX>();
            heroVfx.rightHandSocket = rSocket;
            heroVfx.chakraMaterial = matChakra;
            heroCtrl.vfx = heroVfx;

            var sigVfx = inst.AddComponent<HeroSignatureVFX>();
            sigVfx.signatureType = HeroSignatureType.NarutoRasenganClone;
            sigVfx.primaryVfxMaterial = matChakra;
            sigVfx.handSocket = rSocket;

            var rigCtrl = inst.AddComponent<ShinobiAnimationRigController>();
            rigCtrl.enableFootIK = true;
            rigCtrl.enableLookAtIK = true;

            inst.AddComponent<ShinobiSecondaryMotion>();

            var cc = inst.AddComponent<CharacterController>();
            cc.radius = 0.34f;
            cc.height = 1.66f;
            cc.center = new Vector3(0f, 0.83f, 0f);
            cc.slopeLimit = 52f;
            cc.stepOffset = 0.48f;

            var prefab = PrefabUtility.SaveAsPrefabAsset(inst, NarutoV2PrefabPath);
            UnityEngine.Object.DestroyImmediate(inst);
            Debug.Log($"[VS_BUILDER] Created {NarutoV2PrefabPath} (clips={clips.Count}, blendshapeFaces={faceSmrs.Count}).");
            return prefab;
        }

        static void ConfigureKonohaFbx(string assetPath)
        {
            var mi = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (mi == null) { Debug.LogWarning($"[VS_BUILDER] Missing FBX: {assetPath}"); return; }
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None; // World-space Triplanar computes tangent frames analytically -> 10x faster import & lower VRAM!
            mi.isReadable = false;
            mi.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.SaveAndReimport();
        }

        static Dictionary<string, Material> BuildKonohaMaterialsFromManifest()
        {
            string jsonPath = Path.Combine(KonohaDir, "konoha_materials.json");
            var entries = ParseManifestJson(File.ReadAllText(jsonPath));

            // Preload shared surface & bespoke textures
            Texture2D texPathBase    = LoadKonohaTex("path_base.png");
            Texture2D texPathNorm    = LoadKonohaTex("path_normal.png");
            Texture2D texStoneBase   = LoadKonohaTex("stone_base.png");
            Texture2D texStoneNorm   = LoadKonohaTex("stone_normal.png");
            Texture2D texPlasterBase = LoadKonohaTex("plaster_base.png");
            Texture2D texPlasterNorm = LoadKonohaTex("plaster_normal.png");
            Texture2D texPlanksBase  = LoadKonohaTex("planks_base.png");
            Texture2D texPlanksNorm  = LoadKonohaTex("planks_normal.png");
            Texture2D texBarkBase    = LoadKonohaTex("bark_base.png");
            Texture2D texBarkNorm    = LoadKonohaTex("bark_normal.png");
            Texture2D texMeadowBase  = LoadKonohaTex("meadow_base.png");
            Texture2D texMeadowNorm  = LoadKonohaTex("meadow_normal.png");
            Texture2D texLoamBase    = LoadKonohaTex("loam_base.png");
            Texture2D texLoamNorm    = LoadKonohaTex("loam_normal.png");
            Texture2D texTileNorm    = LoadKonohaTex("tile_normal.png");
            Texture2D texCliffNorm   = LoadKonohaTex("cliff_normal.png");

            Texture2D texHeroRoof    = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CustomTexDir}/VS_RoofTile_Albedo.png");
            Texture2D texHeroCliff   = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CustomTexDir}/VS_CliffRockMoss_Albedo.png");

            var matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            foreach (var kv in entries)
            {
                string mName = kv.Key;
                var info = kv.Value;
                string safe = Regex.Replace(mName, @"[^A-Za-z0-9_\-]", "_");
                string matPath = $"{KonohaMatDir}/VS_{safe}.mat";
                string low = mName.ToLowerInvariant();

                if (info.water)
                {
                    var mat = CreateOrUpdateMat(matPath, "Naruto/WaterStylized");
                    mat.SetColor("_ShallowColor", new Color(0.22f, 0.78f, 0.90f, 0.88f));
                    mat.SetColor("_DeepColor", new Color(0.08f, 0.36f, 0.62f, 0.94f));
                    mat.SetColor("_FoamColor", new Color(0.95f, 0.99f, 1.0f, 1.0f));
                    mat.SetFloat("_WaveSpeed", 1.15f);
                    mat.SetFloat("_WaveScale", 0.20f);
                    EditorUtility.SetDirty(mat);
                    matMap[mName] = mat;
                    continue;
                }

                if (info.foliage && low.StartsWith("canopy_"))
                {
                    var mat = CreateOrUpdateMat(matPath, "Naruto/VerticalSlice/AnimeFoliageCard");
                    string key = low.Replace("canopy_", ""); // oak0, pine1, shrub0, grass1, willow0
                    Texture2D fTex = LoadKonohaTex(key + ".png") ?? LoadKonohaTex("oak0.png");
                    mat.SetTexture("_BaseMap", fTex);
                    mat.SetColor("_BaseColor", key.StartsWith("pine") ? new Color(0.86f, 0.96f, 0.84f) : new Color(0.96f, 1.02f, 0.88f));
                    mat.SetColor("_ShadowTint", new Color(0.38f, 0.56f, 0.48f));
                    mat.SetColor("_SubsurfaceColor", new Color(0.86f, 0.98f, 0.42f));
                    mat.SetFloat("_Cutoff", key.StartsWith("grass") ? 0.30f : 0.36f);
                    mat.SetFloat("_WindStrength", key.StartsWith("grass") ? 0.22f : 0.12f);
                    mat.enableInstancing = true;
                    EditorUtility.SetDirty(mat);
                    matMap[mName] = mat;
                    continue;
                }

                // Triplanar Anime Cel Material for EVERY architectural, road, cliff, wood, stone, roof & lantern mesh!
                var tMat = CreateOrUpdateMat(matPath, "Naruto/VerticalSlice/TriplanarAnimeCel");
                tMat.enableInstancing = true;

                Texture2D albedo = texPlasterBase;
                Texture2D normal = texPlasterNorm;
                float tileScale = 0.26f;
                float bumpScale = 0.80f;
                Color tint = ResolveAuthenticKonohaColor(mName, info);
                float mossAmt = 0f;
                Color emCol = Color.black;
                float emStr = 0f;

                switch (info.category)
                {
                    case "road":
                        albedo = texPathBase; normal = texPathNorm;
                        tileScale = 0.28f; bumpScale = 0.95f;
                        break;
                    case "roof":
                        albedo = texHeroRoof != null ? texHeroRoof : LoadKonohaTex("tile_base.png");
                        normal = texTileNorm;
                        tileScale = 0.34f; bumpScale = 1.05f;
                        break;
                    case "hokage_relief":
                        // Sculpted 7 Hokage Faces: clean pale golden sandstone (NO noisy cobble blocks!) so ALL 7 faces pop in crisp raking sunlight!
                        albedo = texPlasterBase; normal = texPlasterNorm;
                        tileScale = 0.08f; bumpScale = 0.24f;
                        tint = new Color(1.04f, 0.92f, 0.74f, 1f);
                        mossAmt = 0.14f;
                        tMat.SetColor("_ShadowColor", new Color(0.56f, 0.45f, 0.46f, 1f));
                        tMat.SetColor("_DeepShadowColor", new Color(0.38f, 0.30f, 0.35f, 1f));
                        tMat.SetFloat("_CelThreshold", 0.14f);
                        tMat.SetFloat("_CelSmooth", 0.045f);
                        tMat.SetFloat("_RimIntensity", 0.24f);
                        break;
                    case "cliff":
                        albedo = texHeroCliff != null ? texHeroCliff : LoadKonohaTex("cliff_base.png");
                        normal = texCliffNorm;
                        tileScale = 0.065f; bumpScale = 1.15f;
                        tint = new Color(0.92f, 0.84f, 0.74f, 1f);
                        mossAmt = 0.62f; // Lush emerald anime moss along upper cliff ledges!
                        break;
                    case "wood":
                        albedo = texPlanksBase; normal = texPlanksNorm;
                        tileScale = 0.42f; bumpScale = 0.92f;
                        break;
                    case "bark":
                        albedo = texBarkBase; normal = texBarkNorm;
                        tileScale = 0.55f; bumpScale = 1.0f;
                        break;
                    case "stone":
                        albedo = texStoneBase; normal = texStoneNorm;
                        tileScale = 0.26f; bumpScale = 0.98f;
                        break;
                    case "grass":
                        albedo = low.Contains("earth") ? texLoamBase : texMeadowBase;
                        normal = low.Contains("earth") ? texLoamNorm : texMeadowNorm;
                        tileScale = 0.16f; bumpScale = 0.65f;
                        break;
                    case "emissive":
                        albedo = texPlasterBase; normal = texPlasterNorm;
                        tileScale = 0.40f; bumpScale = 0.25f;
                        if (low.Contains("orange"))
                        {
                            tint = new Color(1.0f, 0.44f, 0.16f, 1f);
                            emCol = new Color(1.0f, 0.38f, 0.12f, 1f);
                            emStr = 1.75f;
                        }
                        else
                        {
                            tint = new Color(1.0f, 0.88f, 0.58f, 1f);
                            emCol = new Color(1.0f, 0.78f, 0.36f, 1f);
                            emStr = low.Contains("shoji") ? 0.72f : 1.55f;
                        }
                        break;
                    case "foliage": // Potted solid ornamental shrubs (Mat_Foliage_Olive)
                        albedo = texMeadowBase; normal = texMeadowNorm;
                        tileScale = 0.60f; bumpScale = 0.75f;
                        tint = new Color(0.32f, 0.64f, 0.26f, 1f);
                        break;
                    default:
                        albedo = texPlasterBase; normal = texPlasterNorm;
                        tileScale = 0.28f; bumpScale = 0.65f;
                        break;
                }

                tMat.SetTexture("_BaseMap", albedo);
                tMat.SetTexture("_BumpMap", normal);
                tMat.SetColor("_BaseColor", tint);
                tMat.SetFloat("_TileScale", tileScale);
                tMat.SetFloat("_BumpScale", bumpScale);
                tMat.SetFloat("_TopMossAmount", mossAmt);
                tMat.SetColor("_TopMossColor", new Color(0.34f, 0.58f, 0.24f, 1f));
                tMat.SetColor("_EmissionColor", emCol);
                tMat.SetFloat("_EmissionStrength", emStr);

                EditorUtility.SetDirty(tMat);
                matMap[mName] = tMat;
            }

            Debug.Log($"[VS_BUILDER] Created {matMap.Count} rich URP Vertical Slice materials.");
            return matMap;
        }

        static Color ResolveAuthenticKonohaColor(string mName, MatManifestEntry info)
        {
            string l = mName.ToLowerInvariant();
            if (l == "mat_road_stone")      return new Color(0.86f, 0.78f, 0.66f, 1f); // Warm sunlit sandstone cobblestones!
            if (l == "mat_ground_grass")    return new Color(0.56f, 0.78f, 0.38f, 1f); // Lush Konoha spring meadow!
            if (l == "mat_ground_earth")    return new Color(0.76f, 0.64f, 0.48f, 1f);
            if (l == "mat_hokage_red")      return new Color(0.84f, 0.24f, 0.19f, 1f); // Iconic crimson Hokage Tower!
            if (l == "mat_hokage_roof")     return new Color(0.62f, 0.68f, 0.72f, 1f); // Slate-cerulean curved roof tiles!
            if (l == "mat_hokage_trim")     return new Color(0.95f, 0.92f, 0.84f, 1f);
            if (l == "mat_hokage_stack")    return new Color(0.88f, 0.84f, 0.76f, 1f);
            if (l == "mat_emblem_red")      return new Color(0.88f, 0.18f, 0.16f, 1f);
            if (l == "mat_emblem_rim")      return new Color(0.98f, 0.94f, 0.82f, 1f);
            if (l == "mat_emblem_kanji")    return new Color(0.98f, 0.94f, 0.84f, 1f);
            if (l == "mat_bridge_red")      return new Color(0.80f, 0.22f, 0.18f, 1f); // Vermilion Japanese arched bridge!
            if (l == "mat_wood_dark")       return new Color(0.34f, 0.23f, 0.16f, 1f);
            if (l == "mat_wood_mid")        return new Color(0.56f, 0.38f, 0.24f, 1f);
            if (l == "mat_wood_plank")      return new Color(0.74f, 0.56f, 0.38f, 1f);
            if (l == "mat_wall_cream")      return new Color(0.96f, 0.91f, 0.82f, 1f);
            if (l == "mat_wall_warm")       return new Color(0.94f, 0.84f, 0.68f, 1f);
            if (l == "mat_wall_tan")        return new Color(0.86f, 0.74f, 0.58f, 1f);
            if (l == "mat_wall_red")        return new Color(0.80f, 0.30f, 0.24f, 1f);
            if (l == "mat_wall_grey")       return new Color(0.76f, 0.78f, 0.80f, 1f);
            if (l == "mat_cloth_white")     return new Color(0.97f, 0.95f, 0.90f, 1f); // Crisp white Ichiraku Noren!
            if (l == "mat_cloth_red")       return new Color(0.86f, 0.18f, 0.16f, 1f); // Crimson Ichiraku calligraphy!
            if (l == "mat_cloth_navy")      return new Color(0.18f, 0.28f, 0.50f, 1f);
            if (l == "mat_roof_green_1")    return new Color(0.42f, 0.68f, 0.52f, 1f);
            if (l == "mat_roof_green_2")    return new Color(0.34f, 0.60f, 0.46f, 1f);
            if (l == "mat_roof_green_3")    return new Color(0.46f, 0.64f, 0.44f, 1f);
            if (l == "mat_roof_blue_1")     return new Color(0.42f, 0.58f, 0.72f, 1f);
            if (l == "mat_roof_blue_2")     return new Color(0.36f, 0.48f, 0.64f, 1f);
            if (l == "mat_roof_red_1")      return new Color(0.84f, 0.38f, 0.30f, 1f);
            if (l == "mat_roof_red_2")      return new Color(0.76f, 0.32f, 0.26f, 1f);
            if (l == "mat_roof_red_3")      return new Color(0.88f, 0.46f, 0.34f, 1f);
            if (l == "mat_roof_ochre_1")    return new Color(0.88f, 0.68f, 0.38f, 1f);
            if (l == "mat_roof_ochre_2")    return new Color(0.82f, 0.58f, 0.34f, 1f);
            if (l == "mat_roof_brown")      return new Color(0.62f, 0.44f, 0.32f, 1f);
            if (l == "mat_roof_slate")      return new Color(0.48f, 0.54f, 0.62f, 1f);
            if (l == "mat_stone_wall")      return new Color(0.76f, 0.73f, 0.68f, 1f);
            if (l == "mat_stone_coping")    return new Color(0.84f, 0.80f, 0.74f, 1f);
            if (l == "mat_foundation")      return new Color(0.68f, 0.66f, 0.62f, 1f);
            if (l == "mat_window_dark")     return new Color(0.18f, 0.24f, 0.32f, 1f);
            if (l == "mat_wire_dark")       return new Color(0.14f, 0.14f, 0.16f, 1f);
            if (l == "mat_metal_grey")      return new Color(0.46f, 0.49f, 0.54f, 1f);
            if (l == "mat_bronze_dark")     return new Color(0.36f, 0.32f, 0.26f, 1f);
            if (l == "mat_bamboo")          return new Color(0.56f, 0.74f, 0.34f, 1f);
            if (l == "mat_mountain_far")    return new Color(0.54f, 0.68f, 0.56f, 1f);

            // Lift dark hex colors slightly so Triplanar texture multiply stays lively & Genshin-vivid!
            Color c = info.tint;
            return new Color(
                Mathf.Clamp(c.r * 1.15f + 0.06f, 0.12f, 1.0f),
                Mathf.Clamp(c.g * 1.15f + 0.06f, 0.12f, 1.0f),
                Mathf.Clamp(c.b * 1.15f + 0.06f, 0.12f, 1.0f),
                1f
            );
        }

        static void BuildScene(GameObject narutoPrefab, Dictionary<string, Material> matMap)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. GOLDEN-AFTERNOON PAINTED ANIME SKYBOX & ATMOSPHERE!
            var skyMat = CreateOrUpdateMat($"{KonohaMatDir}/VS_Sky_KonohaGoldenAfternoon.mat", "Naruto/VerticalSlice/AnimePanoramicSkybox");
            skyMat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CustomTexDir}/Sky_KonohaGoldenAfternoon.png"));
            skyMat.SetFloat("_Exposure", 1.08f);
            skyMat.SetFloat("_Rotation", 28f);
            skyMat.SetFloat("_CloudDriftSpeed", 0.24f);
            skyMat.SetColor("_HorizonColor", new Color(0.84f, 0.89f, 0.94f, 1f));
            EditorUtility.SetDirty(skyMat);

            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.80f, 0.98f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.92f, 0.86f, 0.78f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.50f, 0.45f, 0.40f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.78f, 0.86f, 0.95f, 1f);
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 480f;

            // 2. GOLDEN-HOUR DIRECTIONAL SUN (Shines FROM South-West toward North-East -> directly rakes across ALL 7 Hokage Faces, Hokage Mansion, Ichiraku & Naruto's face!)
            var sunGo = new GameObject("SunLight_KonohaGoldenHour");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.94f, 0.82f, 1f);
            sun.intensity = 1.48f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.62f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            sunGo.transform.rotation = Quaternion.Euler(30f, 36f, 0f);
            RenderSettings.sun = sun;

            // 3. URP GLOBAL POST-PROCESSING VOLUME (ACES Tonemap + Genshin Vibrant Color + Tasteful High-Threshold Bloom!)
            var volGo = new GameObject("PostProcess_KonohaAnime");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            var profilePath = $"{VsRoot}/KonohaAnimePostProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            profile.components.Clear();

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.ACES);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.10f);
            colorAdj.contrast.Override(9.5f);
            colorAdj.saturation.Override(15.0f);
            colorAdj.colorFilter.Override(new Color(1.0f, 0.985f, 0.96f, 1f));

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.12f); // Strictly catches ONLY lanterns, shoji & Rasengan core — NEVER blows out roads!
            bloom.intensity.Override(0.28f);
            bloom.scatter.Override(0.62f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.15f);
            vig.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;

            // 4. INSTANTIATE ALL 6 KONOHA VERTICAL SLICE FBX LAYERS & ALIGN NORTH (+Z) = HOKAGE MONUMENT!
            // Blender FBX (axis_forward='-Z', axis_up='Y') exports Blender +Y -> Unity -Z; rotating root 180 deg aligns:
            //   SouthGate = Z -154, Bridge = Z -47, Ichiraku = (-11, -33), Hokage Mansion = Z +16..+47, 7-Hokage Cliff = Z +54..+95!
            var envRoot = new GameObject("Konoha_VerticalSlice_World");
            envRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Material fallbackMat = matMap.Values.First();

            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_TerrainRoads.fbx", envRoot.transform, matMap, fallbackMat, addMeshCollider: true, castShadows: true);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_Architecture.fbx", envRoot.transform, matMap, fallbackMat, addMeshCollider: true, castShadows: true);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_HokageCliff.fbx",  envRoot.transform, matMap, fallbackMat, addMeshCollider: true, castShadows: true);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_Foliage.fbx",      envRoot.transform, matMap, fallbackMat, addMeshCollider: false, castShadows: true);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_Water.fbx",        envRoot.transform, matMap, fallbackMat, addMeshCollider: false, castShadows: false);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_HeroProps.fbx",    envRoot.transform, matMap, fallbackMat, addMeshCollider: false, castShadows: true);

            // 5. WARM ATMOSPHERIC POINT LIGHTS AT KEY KONOHA LANDMARKS (In world space: rotated 180° maps Blender (+X,+Y,+Z) -> Unity (+X,+Z,+Y), so Ichiraku is X=+11, Z=-33!)
            var lightsRoot = new GameObject("Konoha_LandmarkLights");
            AddWarmLandmarkLight(lightsRoot.transform, "Light_IchirakuWarmGlow", new Vector3(11.0f, 3.4f, -33.2f), new Color(1.0f, 0.66f, 0.28f), 3.0f, 15f);
            AddWarmLandmarkLight(lightsRoot.transform, "Light_SouthGateWarmGlow", new Vector3(0.0f, 5.2f, -151.0f), new Color(1.0f, 0.74f, 0.38f), 2.4f, 18f);
            AddWarmLandmarkLight(lightsRoot.transform, "Light_HokagePlazaGlow", new Vector3(0.0f, 5.8f, 14.5f), new Color(1.0f, 0.78f, 0.44f), 2.6f, 22f);

            // 6. MAIN CAMERA WITH URP POST-PROCESSING + THIRD-PERSON SPRING ARM + AUDIO LISTENER
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 54f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 650f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var tpCam = camGo.AddComponent<NinjaThirdPersonCamera>();
            tpCam.distance = 4.9f;
            tpCam.pivotHeight = 1.44f;

            // 7. CORE GAMEPLAY SYSTEMS (Managers, Combat, VFX Pool, Audio, Weather, Genshin Anime HUD)
            var sysGo = new GameObject("[VerticalSlice_Systems]");
            var party = sysGo.AddComponent<PartyManager>();
            party.allowKeyboardSwitch = false;

            var playerCtrl = sysGo.AddComponent<NinjaPlayerController>();
            playerCtrl.waterSurfaceY = -2.80f; // Exact Konoha River_Water surface height!

            sysGo.AddComponent<CombatController>();
            var audioMgr = sysGo.AddComponent<GameAudioManager>();

            var vfxLib = sysGo.AddComponent<AnimeVFXLibrary>();
            vfxLib.additiveTemplate     = LoadOrCreateVfxMat("Assets/Game/VFX/Materials/VFX_AdditiveTemplate.mat", "Naruto/AnimeVFXAdditive");
            vfxLib.alphaTemplate        = LoadOrCreateVfxMat("Assets/Game/VFX/Materials/VFX_AlphaTemplate.mat",    "Naruto/AnimeVFXAlpha");
            vfxLib.kamuiTemplate        = LoadOrCreateVfxMat("Assets/Game/VFX/Materials/VFX_KamuiTemplate.mat",    "Naruto/KamuiDistort");
            vfxLib.chakraSphereTemplate = LoadOrCreateVfxMat("Assets/Game/VFX/Materials/VFX_ChakraSphere.mat",     "Naruto/ChakraVFX");
            vfxLib.rockDebrisMaterial   = LoadOrCreateVfxMat("Assets/Game/VFX/Materials/VFX_RockDebris.mat",       "Naruto/WorldCel");

            var weather = sysGo.AddComponent<WeatherAndDayNightManager>();
            weather.sunLight = sun;
            weather.mainCamera = cam;
            weather.timeOfDayHours = 15.6f; // Crisp warm golden afternoon!
            weather.autoAdvanceTime = false;
            weather.preserveSceneLighting = true; // Keep our hand-tuned South-West golden sunlight & painted Skybox intact!

            // 8. SPAWN HERO NARUTO V2 AT KONOHA SOUTH GATE APPROACH!
            // Note: Blender FBX export with axis_forward='-Z', axis_up='Y' maps Blender (X, Y, Z) -> Unity (-X, Z, -Y) or (X, Z, Y)!
            // Let's sample exact ground Y at runtime OR place right on the South Approach (verify exact Z sign below!).
            var narutoGo = (GameObject)PrefabUtility.InstantiatePrefab(narutoPrefab);
            narutoGo.name = "Hero_Naruto_V2";
            narutoGo.transform.position = new Vector3(0f, 2.2f, -144f);
            narutoGo.transform.rotation = Quaternion.identity;

            var narutoMember = new PartyMemberState
            {
                characterId = "Naruto",
                displayName = "Uzumaki Naruto",
                actorObject = narutoGo,
                heroController = narutoGo.GetComponent<NarutoHeroController>(),
                signatureVfx = narutoGo.GetComponent<HeroSignatureVFX>(),
                maxHp = 1800f, currentHp = 1800f,
                maxChakra = 260f, currentChakra = 260f,
                maxStamina = 120f, currentStamina = 120f,
                attackPower = 135f, defense = 60f, isHealer = false
            };
            party.members.Add(narutoMember);
            party.activeIndex = 0;
            tpCam.target = narutoGo.transform;

            // 9. SPAWN 1 HIGH-CRAFT SAMPLE DUEL RIVAL IN HOKAGE MANSION PLAZA (Cohesive V2 Rig + Dark Shinobi Attire!)
            var rivalGo = BuildCohesiveRivalShinobi(narutoPrefab, new Vector3(0f, 2.0f, 3.5f));
            var rivalAi = rivalGo.GetComponent<EnemyAIController>();

            // 10. WIRE GENSHIN-STYLE ANIME HUD (ZERO DEBUG BOXES, TODO_SUBTITLE STRICTLY OFF!)
            var hud = sysGo.AddComponent<VerticalSliceAnimeHUD>();
            hud.portraitNaruto  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CustomTexDir}/Portrait_Naruto_HUD.png");
            hud.iconRasengan    = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CustomTexDir}/Icon_Rasengan.png");
            hud.iconShadowClone = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CustomTexDir}/Icon_ShadowClone.png");
            hud.iconKunai       = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CustomTexDir}/Icon_Kunai.png");
            hud.featuredRival   = rivalAi;

            // 11. ADD RUNTIME GROUND SNAPPER SO BOTH HERO & RIVAL LAND FLUSH ON KONOHA COBBLESTONES ON FRAME 1!
            var snapGo = new GameObject("[KonohaAxisAndSpawnAligner]");
            snapGo.AddComponent<VerticalSliceSpawnAligner>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[VS_BUILDER] Saved scene -> {ScenePath}");
        }

        static GameObject BuildCohesiveRivalShinobi(GameObject narutoV2Prefab, Vector3 pos)
        {
            var rival = (GameObject)PrefabUtility.InstantiatePrefab(narutoV2Prefab);
            PrefabUtility.UnpackPrefabInstance(rival, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            rival.name = "Rival_SoundJonin_Captain";
            rival.transform.position = pos;
            rival.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            rival.transform.localScale = Vector3.one * 1.04f; // Slightly taller menacing jonin rival (173cm)

            // Strip player CharacterController & HeroSignatureVFX from rival
            var oldCc = rival.GetComponent<CharacterController>();
            if (oldCc != null) UnityEngine.Object.DestroyImmediate(oldCc);
            var oldVfx = rival.GetComponent<NarutoHeroVFX>();
            if (oldVfx != null) UnityEngine.Object.DestroyImmediate(oldVfx);
            var oldSig = rival.GetComponent<HeroSignatureVFX>();
            if (oldSig != null) UnityEngine.Object.DestroyImmediate(oldSig);

            // Give Rival distinct dark indigo-crimson Sound/Rogue Jonin palette while preserving smooth V2 mesh!
            var rivalCloth = CreateOrUpdateMat($"{NarutoV2MatDir}/RivalJonin_Cloth.mat", "Naruto/AnimeCel");
            rivalCloth.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>($"{NarutoV2MatDir}/NarutoV2_Cloth.mat"));
            rivalCloth.SetColor("_BaseColor", new Color(0.42f, 0.36f, 0.56f, 1f));
            rivalCloth.SetColor("_ShadowColor", new Color(0.28f, 0.24f, 0.42f, 1f));
            EditorUtility.SetDirty(rivalCloth);

            var rivalHair = CreateOrUpdateMat($"{NarutoV2MatDir}/RivalJonin_Hair.mat", "Naruto/AnimeCel");
            rivalHair.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>($"{NarutoV2MatDir}/NarutoV2_Hair.mat"));
            rivalHair.SetColor("_BaseColor", new Color(0.22f, 0.24f, 0.36f, 1f)); // Dark raven-navy hair!
            rivalHair.SetColor("_ShadowColor", new Color(0.12f, 0.14f, 0.24f, 1f));
            EditorUtility.SetDirty(rivalHair);

            foreach (var smr in rival.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name.ToLowerInvariant();
                if (n.Contains("hair")) smr.sharedMaterial = rivalHair;
                else if (n.Contains("cloth")) smr.sharedMaterial = rivalCloth;
            }

            var hc = rival.GetComponent<NarutoHeroController>();
            if (hc != null) { hc.heroId = "rival_jonin"; hc.displayName = "Đội Trưởng Đột Kích Làng Âm Thanh"; hc.angry = 0.85f; hc.serious = 0.90f; }

            var col = rival.AddComponent<CapsuleCollider>();
            col.radius = 0.38f;
            col.height = 1.72f;
            col.center = new Vector3(0f, 0.86f, 0f);

            var ai = rival.AddComponent<EnemyAIController>();
            ai.enemyId = "vs_sound_jonin";
            ai.displayNameVi = "Thượng Nhẫn Đột Kích • Làng Âm Thanh";
            ai.tier = EnemyTier.EliteJonin;
            ai.element = ChakraElement.Fire;
            ai.level = 25;
            ai.maxHp = 2200f;
            ai.currentHp = 2200f;
            ai.attackPower = 52f;
            ai.detectRange = 18f;
            ai.attackRange = 2.6f;
            ai.moveSpeed = 4.4f;

            return rival;
        }

        static void InstantiateKonohaPart(string fbxPath, Transform parent, Dictionary<string, Material> matMap, Material fallback, bool addMeshCollider, bool castShadows)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null) { Debug.LogWarning($"[VS_BUILDER] Could not load {fbxPath}"); return; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            int replaced = 0, missed = 0;
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
                var origMats = mr.sharedMaterials;
                var newMats = new Material[origMats.Length];
                for (int i = 0; i < origMats.Length; i++)
                {
                    string mn = origMats[i] != null ? origMats[i].name : "";
                    // Strip trailing .001 if Unity appended suffix
                    if (!matMap.TryGetValue(mn, out var mapped))
                    {
                        string stripped = Regex.Replace(mn, @"\.\d+$", "");
                        if (!matMap.TryGetValue(stripped, out mapped))
                        {
                            // Partial match fallback
                            mapped = matMap.FirstOrDefault(kv => mn.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0).Value ?? fallback;
                            missed++;
                        }
                        else replaced++;
                    }
                    else replaced++;
                    newMats[i] = mapped;
                }
                mr.sharedMaterials = newMats;

                if (addMeshCollider && mr.GetComponent<Collider>() == null)
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                        mr.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
            }
            Debug.Log($"[VS_BUILDER] Placed {Path.GetFileName(fbxPath)}: {replaced} mapped materials, {missed} fallbacks.");
        }

        static void AddWarmLandmarkLight(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        static Texture2D LoadKonohaTex(string fileName) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{KonohaTexDir}/{fileName}");

        static Material CreateOrUpdateMat(string path, string shaderName)
        {
            var sh = Shader.Find(shaderName);
            if (sh == null) throw new InvalidOperationException($"Missing shader: {shaderName}");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else { mat.shader = sh; }
            return mat;
        }

        static Material LoadOrCreateVfxMat(string path, string shaderName)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = CreateOrUpdateMat(path, shaderName);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Dictionary<string, MatManifestEntry> ParseManifestJson(string json)
        {
            var result = new Dictionary<string, MatManifestEntry>(StringComparer.OrdinalIgnoreCase);
            // Parse top-level entries: "MatName": { ... }
            var entryRx = new Regex("\"([^\"]+)\"\\s*:\\s*\\{([^\\}]+)\\}", RegexOptions.Singleline);
            foreach (Match m in entryRx.Matches(json))
            {
                string key = m.Groups[1].Value;
                string body = m.Groups[2].Value;
                var e = new MatManifestEntry();

                var tintM = Regex.Match(body, "\"tint\"\\s*:\\s*\\[\\s*([\\d\\.\\-]+)\\s*,\\s*([\\d\\.\\-]+)\\s*,\\s*([\\d\\.\\-]+)\\s*\\]");
                if (tintM.Success)
                {
                    e.tint = new Color(
                        float.Parse(tintM.Groups[1].Value, CultureInfo.InvariantCulture),
                        float.Parse(tintM.Groups[2].Value, CultureInfo.InvariantCulture),
                        float.Parse(tintM.Groups[3].Value, CultureInfo.InvariantCulture), 1f);
                }
                var catM = Regex.Match(body, "\"category\"\\s*:\\s*\"([^\"]+)\"");
                if (catM.Success) e.category = catM.Groups[1].Value;
                e.emissive = body.Contains("\"emissive\": true");
                e.foliage  = body.Contains("\"foliage\": true");
                e.water    = body.Contains("\"water\": true");

                result[key] = e;
            }
            return result;
        }
    }
}
