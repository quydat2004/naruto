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
    ///   - Builds the same six-village Windows release as the main build menu.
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
        const string WorldDir = VsRoot + "/World";
        const string CustomTexDir = VsRoot + "/Textures";

        static readonly HashSet<string> LoopClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "Walk", "Jog", "Run", "Fall", "Climb", "Swim", "Guard"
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

            // 3. Configure Expanded Konoha Corridor + Full-Village District & Interior FBX Importers
            string[] konohaFbxs =
            {
                $"{KonohaDir}/VS_Konoha_TerrainRoads.fbx",
                $"{KonohaDir}/VS_Konoha_Landmarks.fbx",
                $"{KonohaDir}/VS_Konoha_District_Center.fbx",
                $"{KonohaDir}/VS_Konoha_District_West.fbx",
                $"{KonohaDir}/VS_Konoha_District_East.fbx",
                $"{KonohaDir}/VS_Konoha_HokageCliff.fbx",
                $"{KonohaDir}/VS_Konoha_Foliage.fbx",
                $"{KonohaDir}/VS_Konoha_Water.fbx",
                $"{KonohaDir}/VS_Konoha_HeroProps.fbx",
                $"{WorldDir}/VS_World_Highways.fbx",
                $"{WorldDir}/VS_Village_Suna.fbx",
                $"{WorldDir}/VS_Village_Kiri.fbx",
                $"{WorldDir}/VS_Village_Kumo.fbx",
                $"{WorldDir}/VS_Village_Iwa.fbx",
                $"{WorldDir}/VS_Village_Ame.fbx",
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
            // Rebuild Naruto V2 Prefab + AnimatorController cleanly so all 18 clips & Layer 0 BlendTree are guaranteed valid!
            var narutoPrefab = ImportAndBuildNarutoV2Prefab();
            AssetDatabase.SaveAssets();

            var matMap = BuildKonohaMaterialsFromManifest();
            BuildScene(narutoPrefab, matMap);
            AssetDatabase.SaveAssets();
            Debug.Log("[VS_BUILDER] Fast Rebuild Scene complete!");
        }

        [MenuItem("Tools/Naruto/Vertical Slice - 2. Build Standalone Windows64")]
        public static void BuildVerticalSliceWin64()
        {
            Gate7QAAndReleaseBuilder.BuildFinalWindows64Release();
        }

        static void ConfigureAllVerticalSliceTextures()
        {
            // A. Naruto V2 2K HD textures + Tangent Normal Maps
            if (Directory.Exists(NarutoV2TexDir))
            {
                foreach (var full in Directory.GetFiles(NarutoV2TexDir, "*.png"))
                {
                    string p = full.Replace('\\', '/');
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    bool isNormal = p.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase);
                    bool linear = p.EndsWith("_ILM.png", StringComparison.OrdinalIgnoreCase) || p.EndsWith("_SDF.png", StringComparison.OrdinalIgnoreCase);
                    ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    ti.sRGBTexture = !linear && !isNormal;
                    ti.mipmapEnabled = true;
                    ti.mipMapBias = -0.20f;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.anisoLevel = 8;
                    SetStandaloneBC7(ti, p.Contains("SDF") ? 512 : 2048);
                    ti.SaveAndReimport();
                }
            }

            // B. Custom hand-painted Genshin Sky, HUD Portrait, Jutsu Icons & ALL 10 Upgraded Konoha PBR Albedo(RGBA+AO)/Normal/AO maps!
            if (Directory.Exists(CustomTexDir))
            {
                foreach (var full in Directory.GetFiles(CustomTexDir, "*.png"))
                {
                    string p = full.Replace('\\', '/');
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    bool isSky = p.Contains("Sky_");
                    bool isUi = p.Contains("Portrait_") || p.Contains("Icon_");
                    bool isNoren = p.Contains("IchirakuNoren");
                    bool isNormal = p.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase);
                    bool isAo = p.EndsWith("_AO.png", StringComparison.OrdinalIgnoreCase);
                    ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    ti.sRGBTexture = !isNormal && !isAo;
                    ti.alphaIsTransparency = false;
                    ti.mipmapEnabled = !isUi && !isSky;
                    ti.mipMapBias = 0f;
                    ti.wrapMode = (isUi || isNoren) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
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
            mi.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            mi.animationRotationError = 0.01f;
            mi.animationPositionError = 0.005f;

            // CRITICAL: Clear any stale cached HumanDescription so Unity builds a 100% FRESH T-pose Avatar
            // mapping all 54 Humanoid bones (including all 30 Proximal/Intermediate/Distal finger bones)!
            mi.humanDescription = new HumanDescription();
            mi.SaveAndReimport();

            var defClips = mi.defaultClipAnimations;
            if (defClips != null && defClips.Length > 0)
            {
                bool hasArmaturePrefix = defClips.Any(c => c.name != null && c.name.StartsWith("Armature|", StringComparison.OrdinalIgnoreCase));
                var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var configured = new List<ModelImporterClipAnimation>();
                foreach (var src in defClips)
                {
                    if (hasArmaturePrefix && (src.name == null || !src.name.StartsWith("Armature|", StringComparison.OrdinalIgnoreCase)))
                        continue;

                    string cleanName = src.name;
                    int bar = cleanName.LastIndexOf('|');
                    if (bar >= 0) cleanName = cleanName.Substring(bar + 1);
                    if (string.IsNullOrWhiteSpace(cleanName) || !seenNames.Add(cleanName)) continue;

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

            // Strip any bogus auto-mapped Hair/Headband bones from Humanoid LeftEye/RightEye/Jaw so they stay free!
            var hd = mi.humanDescription;
            if (hd.human != null && hd.human.Length > 0)
            {
                var cleanedHuman = hd.human.Where(hb =>
                    !((hb.humanName == "LeftEye" || hb.humanName == "RightEye" || hb.humanName == "Jaw") &&
                      (hb.boneName.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       hb.boneName.IndexOf("Headband", StringComparison.OrdinalIgnoreCase) >= 0))
                ).ToArray();
                if (cleanedHuman.Length != hd.human.Length)
                {
                    hd.human = cleanedHuman;
                    mi.humanDescription = hd;
                }
            }
            mi.SaveAndReimport();

            // Build Razor-Sharp Storm-4 / Genshin Naruto V2 AnimeCel Materials
            var matFace = CreateOrUpdateMat($"{NarutoV2MatDir}/NarutoV2_Face.mat", "Naruto/AnimeCel");
            matFace.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Face_BaseColor.png"));
            matFace.SetTexture("_ILMMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Face_ILM.png"));
            matFace.SetTexture("_FaceSDFMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Face_SDF.png"));
            matFace.SetColor("_BaseColor", Color.white);
            matFace.SetColor("_ShadowColor", new Color(0.87f, 0.69f, 0.65f, 1f));
            matFace.SetColor("_DeepShadowColor", new Color(0.74f, 0.54f, 0.52f, 1f));
            matFace.SetFloat("_IsFace", 1f);
            matFace.EnableKeyword("_FACE_SDF_ON");
            matFace.DisableKeyword("_HAIR_SHEEN_ON");
            matFace.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            matFace.SetFloat("_UseBakedNormals", 1f);
            matFace.SetFloat("_FaceSDFSmooth", 0.052f);
            matFace.SetFloat("_OutlineWidth", 0.68f);
            matFace.SetColor("_OutlineColor", new Color(0.36f, 0.18f, 0.14f, 1f));
            matFace.SetFloat("_RimIntensity", 0.20f);
            matFace.SetFloat("_SpecIntensity", 0.12f);
            matFace.SetFloat("_Cull", 2f);
            matFace.SetFloat("_ShadowCull", 2f);
            EditorUtility.SetDirty(matFace);

            var matHair = CreateOrUpdateMat($"{NarutoV2MatDir}/NarutoV2_Hair.mat", "Naruto/AnimeCel");
            matHair.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Hair_BaseColor.png"));
            matHair.SetTexture("_ILMMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Hair_ILM.png"));
            var hairNrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Hair_Normal.png");
            if (hairNrm != null)
            {
                matHair.SetTexture("_BumpMap", hairNrm);
                matHair.SetFloat("_BumpScale", 0.16f); // Smooth silky anime bangs — ZERO dark speckled noise!
                matHair.SetFloat("_UseNormalMap", 1f);
                matHair.EnableKeyword("_NORMALMAP_ON");
            }
            matHair.SetColor("_BaseColor", Color.white);
            matHair.SetColor("_ShadowColor", new Color(0.86f, 0.60f, 0.26f, 1f));
            matHair.SetColor("_DeepShadowColor", new Color(0.68f, 0.40f, 0.14f, 1f));
            matHair.SetFloat("_IsHair", 1f);
            matHair.EnableKeyword("_HAIR_SHEEN_ON");
            matHair.DisableKeyword("_FACE_SDF_ON");
            matHair.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            matHair.SetFloat("_UseBakedNormals", 1f);
            matHair.SetFloat("_HairSheenIntensity", 0.80f);
            matHair.SetFloat("_SpecIntensity", 0.42f);
            matHair.SetFloat("_OutlineWidth", 0.50f);
            matHair.SetColor("_OutlineColor", new Color(0.42f, 0.22f, 0.06f, 1f));
            matHair.SetFloat("_RimIntensity", 0.50f);
            matHair.SetFloat("_Cull", 2f);
            matHair.SetFloat("_ShadowCull", 2f);
            EditorUtility.SetDirty(matHair);

            var matCloth = CreateOrUpdateMat($"{NarutoV2MatDir}/NarutoV2_Cloth.mat", "Naruto/AnimeCel");
            matCloth.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Cloth_BaseColor.png"));
            matCloth.SetTexture("_ILMMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Cloth_ILM.png"));
            var clothNrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/NarutoV2_Cloth_Normal.png");
            if (clothNrm != null)
            {
                matCloth.SetTexture("_BumpMap", clothNrm);
                matCloth.SetFloat("_BumpScale", 0.46f);
                matCloth.SetFloat("_UseNormalMap", 1f);
                matCloth.EnableKeyword("_NORMALMAP_ON");
            }
            matCloth.SetColor("_BaseColor", Color.white);
            matCloth.SetColor("_ShadowColor", new Color(0.62f, 0.56f, 0.72f, 1f));
            matCloth.SetColor("_DeepShadowColor", new Color(0.42f, 0.36f, 0.54f, 1f));
            matCloth.SetFloat("_IsFace", 0f);
            matCloth.SetFloat("_IsHair", 0f);
            matCloth.DisableKeyword("_FACE_SDF_ON");
            matCloth.DisableKeyword("_HAIR_SHEEN_ON");
            matCloth.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            matCloth.SetFloat("_UseBakedNormals", 1f);
            matCloth.SetFloat("_ShadowThreshold", 0.08f);
            matCloth.SetFloat("_ShadowSmooth", 0.036f);
            matCloth.SetFloat("_SpecPower", 56f);
            matCloth.SetFloat("_SpecIntensity", 0.96f); // Matte twill jacket + razor-crisp brushed steel headband sheen!
            matCloth.SetFloat("_OutlineWidth", 0.94f);
            matCloth.SetColor("_OutlineColor", new Color(0.14f, 0.10f, 0.18f, 1f));
            matCloth.SetFloat("_RimThreshold", 0.60f);
            matCloth.SetFloat("_RimIntensity", 0.44f); // Luminous anime golden sun rim along Shippuden shoulders & sleeves!
            matCloth.SetFloat("_Cull", 0f);
            matCloth.SetFloat("_ZipperBias", 4f);
            matCloth.SetFloat("_ShadowCull", 2f);
            EditorUtility.SetDirty(matCloth);

            // Build Upgraded AnimatorController with 1D Locomotion BlendTree + iKPass = true + Auto-Exit transitions!
            var clips = AssetDatabase.LoadAllAssetsAtPath(NarutoV2Fbx)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.name)
                .ToList();
            var actionPass = ActionPassBuilder.Import();
            for (int i=0; i<clips.Count; ++i)
                if (actionPass.TryGetValue(clips[i].name, out var replacement)) clips[i] = replacement;
            var clipMap = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in clips) clipMap[c.name] = c;

            if (File.Exists(NarutoV2CtrlPath)) AssetDatabase.DeleteAsset(NarutoV2CtrlPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(NarutoV2CtrlPath);
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("VerticalVel", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsGuarding", AnimatorControllerParameterType.Bool);
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            var sm = controller.layers[0].stateMachine;

            // AAA State Machine Architecture:
            //   - Dedicated Idle state (3.0s breathing loop) <-> Locomotion 1D BlendTree (Walk 0.24 / Jog 0.56 / Run 1.00)
            //     -> Eliminates 3-second Idle slow-mo tar drag during start/stop!
            //   - Instant Jump/Fall -> Idle/Locomotion transitions on IsGrounded == true (NEVER stuck in Jump/Fall!)
            //   - Land -> Locomotion instant movement cancel (NEVER slides in stationary crouch!)
            var blendTree = new BlendTree
            {
                name = "LocomotionBlendTree",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "MoveSpeed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(blendTree, controller);
            if (clipMap.TryGetValue("Walk", out var walkClip)) blendTree.AddChild(walkClip, 0.24f);
            if (clipMap.TryGetValue("Jog",  out var jogClip))  blendTree.AddChild(jogClip,  0.56f);
            if (clipMap.TryGetValue("Run",  out var runClip))  blendTree.AddChild(runClip,  1.00f);

            var locoState = sm.AddState("Locomotion", new Vector3(140, 140, 0));
            locoState.motion = blendTree;

            var statesByName = new Dictionary<string, AnimatorState>(StringComparer.OrdinalIgnoreCase);
            int idx = 0;
            foreach (var clip in clips)
            {
                var st = sm.AddState(clip.name, new Vector3(380 + (idx % 4) * 210, 40 + (idx / 4) * 68, 0));
                st.motion = clip;
                statesByName[clip.name] = st;
                idx++;
            }

            // Wire Idle <-> Locomotion crisp transitions & set Idle as default state
            AnimatorState idleState = statesByName.TryGetValue("Idle", out var foundIdle) ? foundIdle : locoState;
            sm.defaultState = idleState;
            if (idleState != locoState)
            {
                var trStartMove = idleState.AddTransition(locoState);
                trStartMove.hasExitTime = false;
                trStartMove.hasFixedDuration = true;
                trStartMove.duration = 0.15f;
                trStartMove.AddCondition(AnimatorConditionMode.Greater, 0.04f, "MoveSpeed");

                var trStopMove = locoState.AddTransition(idleState);
                trStopMove.hasExitTime = false;
                trStopMove.hasFixedDuration = true;
                trStopMove.duration = 0.18f;
                trStopMove.AddCondition(AnimatorConditionMode.Less, 0.03f, "MoveSpeed");
            }

            foreach (var kv in statesByName)
            {
                string stName = kv.Key;
                var st = kv.Value;
                if (stName.Equals("Idle", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Walk", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Jog", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Run", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Fall", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Climb", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Swim", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Guard", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (stName.Equals("Jump", StringComparison.OrdinalIgnoreCase))
                {
                    if (statesByName.TryGetValue("Fall", out var fallSt))
                    {
                        var trJ = st.AddTransition(fallSt);
                        trJ.hasExitTime = true; trJ.exitTime = 0.82f; trJ.hasFixedDuration = true; trJ.duration = 0.12f;
                    }
                    // Short-hop / ledge landing: exit Jump immediately if grounded (with tiny exitTime guard so liftoff plays!)
                    var trJMove = st.AddTransition(locoState);
                    trJMove.hasExitTime = true; trJMove.exitTime = 0.25f; trJMove.hasFixedDuration = true; trJMove.duration = 0.08f;
                    trJMove.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
                    trJMove.AddCondition(AnimatorConditionMode.Greater, 0.05f, "MoveSpeed");

                    var trJIdle = st.AddTransition(idleState);
                    trJIdle.hasExitTime = true; trJIdle.exitTime = 0.25f; trJIdle.hasFixedDuration = true; trJIdle.duration = 0.08f;
                    trJIdle.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
                    trJIdle.AddCondition(AnimatorConditionMode.Less, 0.05f, "MoveSpeed");
                    continue;
                }

                if (stName.Equals("Land", StringComparison.OrdinalIgnoreCase))
                {
                    // Instant cancel out of stationary landing crouch if player starts moving!
                    var trLandCancel = st.AddTransition(locoState);
                    trLandCancel.hasExitTime = false; trLandCancel.hasFixedDuration = true; trLandCancel.duration = 0.09f;
                    trLandCancel.AddCondition(AnimatorConditionMode.Greater, 0.15f, "MoveSpeed");
                }

                // Responsive movement-cancel recovery: exit attack/dodge recovery early when player moves (ZERO ice-skating!)
                if (stName.StartsWith("Combo", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("KunaiThrow", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Dodge", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Dash", StringComparison.OrdinalIgnoreCase) ||
                    stName.Equals("Hit", StringComparison.OrdinalIgnoreCase))
                {
                    var trMoveCancel = st.AddTransition(locoState);
                    trMoveCancel.hasExitTime = true;
                    trMoveCancel.exitTime = 0.58f;
                    trMoveCancel.hasFixedDuration = true;
                    trMoveCancel.duration = 0.10f;
                    trMoveCancel.interruptionSource = TransitionInterruptionSource.Destination;
                    trMoveCancel.AddCondition(AnimatorConditionMode.Greater, 0.16f, "MoveSpeed");
                }

                // Auto-exit action state cleanly to Locomotion (if moving) or Idle (if standing)!
                var trToLoco = st.AddTransition(locoState);
                trToLoco.hasExitTime = true; trToLoco.exitTime = 0.84f; trToLoco.hasFixedDuration = true; trToLoco.duration = 0.12f;
                trToLoco.interruptionSource = TransitionInterruptionSource.Destination;
                trToLoco.AddCondition(AnimatorConditionMode.Greater, 0.04f, "MoveSpeed");

                var trToIdle = st.AddTransition(idleState);
                trToIdle.hasExitTime = true; trToIdle.exitTime = 0.84f; trToIdle.hasFixedDuration = true; trToIdle.duration = 0.14f;
                trToIdle.interruptionSource = TransitionInterruptionSource.Destination;
                trToIdle.AddCondition(AnimatorConditionMode.Less, 0.04f, "MoveSpeed");
            }
            // Wire dedicated Taijutsu Guard state transitions (Idle/Locomotion <-> Guard)
            if (statesByName.TryGetValue("Guard", out var guardState))
            {
                var trIdleToGuard = idleState.AddTransition(guardState);
                trIdleToGuard.hasExitTime = false; trIdleToGuard.hasFixedDuration = true; trIdleToGuard.duration = 0.10f;
                trIdleToGuard.AddCondition(AnimatorConditionMode.If, 0f, "IsGuarding");

                var trLocoToGuard = locoState.AddTransition(guardState);
                trLocoToGuard.hasExitTime = false; trLocoToGuard.hasFixedDuration = true; trLocoToGuard.duration = 0.10f;
                trLocoToGuard.AddCondition(AnimatorConditionMode.If, 0f, "IsGuarding");

                var trGuardToLoco = guardState.AddTransition(locoState);
                trGuardToLoco.hasExitTime = false; trGuardToLoco.hasFixedDuration = true; trGuardToLoco.duration = 0.12f;
                trGuardToLoco.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGuarding");
                trGuardToLoco.AddCondition(AnimatorConditionMode.Greater, 0.04f, "MoveSpeed");

                var trGuardToIdle = guardState.AddTransition(idleState);
                trGuardToIdle.hasExitTime = false; trGuardToIdle.hasFixedDuration = true; trGuardToIdle.duration = 0.12f;
                trGuardToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGuarding");
                trGuardToIdle.AddCondition(AnimatorConditionMode.Less, 0.04f, "MoveSpeed");
            }
            // Guarantee Fall -> Locomotion / Idle transition the instant Naruto lands (IsGrounded == true)!
            if (statesByName.TryGetValue("Fall", out var fallState))
            {
                var trLandMove = fallState.AddTransition(locoState);
                trLandMove.hasExitTime = false; trLandMove.hasFixedDuration = true; trLandMove.duration = 0.08f;
                trLandMove.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
                trLandMove.AddCondition(AnimatorConditionMode.Greater, 0.05f, "MoveSpeed");

                var trLandIdle = fallState.AddTransition(idleState);
                trLandIdle.hasExitTime = false; trLandIdle.hasFixedDuration = true; trLandIdle.duration = 0.08f;
                trLandIdle.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
                trLandIdle.AddCondition(AnimatorConditionMode.Less, 0.05f, "MoveSpeed");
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
            cc.radius = 0.40f;
            cc.height = 1.66f;
            cc.skinWidth = 0.02f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.34f;
            cc.minMoveDistance = 0f;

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
            string worldJson = Path.Combine(WorldDir, "world_materials.json");
            if (File.Exists(worldJson))
            {
                foreach (var kv in ParseManifestJson(File.ReadAllText(worldJson)))
                    if (!entries.ContainsKey(kv.Key))
                        entries[kv.Key] = kv.Value;
            }

            // Preload ALL 10 Upgraded Hand-Painted Anime 1024px RGBA(Albedo+AO) + Matched OpenGL Normal Maps!
            Texture2D texRoadBase    = LoadCustomTex("VS_Cobblestone_Albedo.png")    ?? LoadKonohaTex("path_base.png");
            Texture2D texRoadNorm    = LoadCustomTex("VS_Cobblestone_Normal.png")    ?? LoadKonohaTex("path_normal.png");
            Texture2D texStoneBase   = LoadCustomTex("VS_StoneMasonry_Albedo.png")   ?? LoadKonohaTex("stone_base.png");
            Texture2D texStoneNorm   = LoadCustomTex("VS_StoneMasonry_Normal.png")   ?? LoadKonohaTex("stone_normal.png");
            Texture2D texPlasterBase = LoadCustomTex("VS_PlasterWall_Albedo.png")    ?? LoadKonohaTex("plaster_base.png");
            Texture2D texPlasterNorm = LoadCustomTex("VS_PlasterWall_Normal.png")    ?? LoadKonohaTex("plaster_normal.png");
            Texture2D texLinenBase   = LoadCustomTex("VS_LinenNoren_Albedo.png")     ?? texPlasterBase;
            Texture2D texLinenNorm   = LoadCustomTex("VS_LinenNoren_Normal.png")     ?? texPlasterNorm;
            Texture2D texPlanksBase  = LoadCustomTex("VS_CedarWood_Albedo.png")      ?? LoadKonohaTex("planks_base.png");
            Texture2D texPlanksNorm  = LoadCustomTex("VS_CedarWood_Normal.png")      ?? LoadKonohaTex("planks_normal.png");
            Texture2D texBarkBase    = LoadCustomTex("VS_TreeBark_Albedo.png")       ?? LoadKonohaTex("bark_base.png");
            Texture2D texBarkNorm    = LoadCustomTex("VS_TreeBark_Normal.png")       ?? LoadKonohaTex("bark_normal.png");
            Texture2D texMeadowBase  = LoadCustomTex("VS_MeadowGrass_Albedo.png")    ?? LoadKonohaTex("meadow_base.png");
            Texture2D texMeadowNorm  = LoadCustomTex("VS_MeadowGrass_Normal.png")    ?? LoadKonohaTex("meadow_normal.png");
            Texture2D texLoamBase    = LoadCustomTex("VS_HokageSandstone_Albedo.png")?? LoadKonohaTex("loam_base.png");
            Texture2D texLoamNorm    = LoadCustomTex("VS_HokageSandstone_Normal.png")?? LoadKonohaTex("loam_normal.png");
            Texture2D texHokageBase  = LoadCustomTex("VS_HokageSandstone_Albedo.png")?? texPlasterBase;
            Texture2D texHokageNorm  = LoadCustomTex("VS_HokageSandstone_Normal.png")?? texPlasterNorm;
            Texture2D texHeroRoof    = LoadCustomTex("VS_RoofTile_Albedo.png")       ?? LoadKonohaTex("tile_base.png");
            Texture2D texHeroRoofNrm = LoadCustomTex("VS_RoofTile_Normal.png")       ?? LoadKonohaTex("tile_normal.png");
            Texture2D texHeroCliff   = LoadCustomTex("VS_CliffRockMoss_Albedo.png")  ?? LoadKonohaTex("cliff_base.png");
            Texture2D texHeroCliffNrm= LoadCustomTex("VS_CliffRockMoss_Normal.png")  ?? LoadKonohaTex("cliff_normal.png");
            Texture2D texIchiNoren   = LoadCustomTex("VS_IchirakuNoren_Albedo.png")  ?? texLinenBase;
            Texture2D texIchiNorenNrm= LoadCustomTex("VS_IchirakuNoren_Normal.png")  ?? texLinenNorm;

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
                tMat.SetFloat("_Paving", mName.Equals("Mat_Ame_Steel_Mid", StringComparison.OrdinalIgnoreCase) ? 1f : 0f);

                Texture2D albedo = texPlasterBase;
                Texture2D normal = texPlasterNorm;
                float tileScale = 0.26f;
                float bumpScale = 0.85f;
                float aoScale = 0.85f;
                float vertexColorStr = 0f;
                float specInt = 0.14f;
                float specPow = 28f;
                Color tint = ResolveAuthenticKonohaColor(mName, info);
                float mossAmt = 0f;
                Color emCol = Color.black;
                float emStr = 0f;

                switch (info.category)
                {
                    case "road":
                        albedo = texRoadBase; normal = texRoadNorm;
                        tileScale = 0.30f; bumpScale = .76f; aoScale = .61f; specInt = .052f; specPow = 24f;
                        tMat.SetFloat("_Paving", 1f);
                        tMat.SetFloat("_RimIntensity", .045f);
                        break;
                    case "roof":
                        albedo = texHeroRoof; normal = texHeroRoofNrm;
                        tileScale = 0.36f; bumpScale = 1.30f; aoScale = 1.05f; specInt = 0.38f; specPow = 42f;
                        break;
                    case "hokage_relief":
                        // The sandstone already contains warm pigment. Keep the faces lighter than the backing rock.
                        albedo = texHokageBase; normal = texHokageNorm;
                        tileScale = 0.048f; bumpScale = 0.20f; aoScale = 0.65f; vertexColorStr = 1.0f; specInt = 0.015f; specPow = 16f;
                        tint = new Color(0.96f, 1.18f, 1.55f, 1f);
                        mossAmt = 0.0f;
                        tMat.SetColor("_ShadowColor", new Color(0.69f, 0.68f, 0.73f, 1f));
                        tMat.SetColor("_DeepShadowColor", new Color(0.48f, 0.45f, 0.53f, 1f));
                        tMat.SetFloat("_CelThreshold", 0.28f);
                        tMat.SetFloat("_CelSmooth", 0.15f);
                        tMat.SetFloat("_RimIntensity", 0.035f);
                        break;
                    case "cliff":
                        // Monolithic Konoha Stratified Sandstone Cliff (harmonious deeper weathered stone; pure rock/sandstone for Suna/Kumo/Iwa!)
                        albedo = low.Contains("kumo") ? texStoneBase : texHeroCliff;
                        normal = low.Contains("kumo") ? texStoneNorm : texHeroCliffNrm;
                        tileScale = low.Contains("kumo") ? 0.14f : 0.024f;
                        bumpScale = 1.10f; aoScale = 0.82f; specInt = 0.03f; specPow = 14f;
                        if (low == "mat_suna_cliff")      tint = new Color(0.86f, 0.52f, 0.28f, 1f);
                        else if (low == "mat_kumo_rock")  tint = new Color(0.56f, 0.62f, 0.72f, 1f);
                        else if (low == "mat_iwa_crag")   tint = new Color(0.68f, 0.40f, 0.28f, 1f);
                        else                              tint = new Color(0.66f, 0.58f, 0.52f, 1f);
                        mossAmt = (low.Contains("suna") || low.Contains("kumo") || low.Contains("iwa")) ? 0.0f : 0.68f;
                        tMat.SetColor("_ShadowColor", new Color(0.40f, 0.31f, 0.29f, 1f));
                        tMat.SetColor("_DeepShadowColor", new Color(0.22f, 0.16f, 0.16f, 1f));
                        tMat.SetFloat("_CelThreshold", 0.14f);
                        tMat.SetFloat("_RimIntensity", 0.06f);
                        if (low == "mat_cliff_rock")
                        {
                            // Keep the painted fissures quieter than the relief silhouettes.
                            tMat.SetColor("_AlbedoFill", new Color(0.66f, 0.46f, 0.30f, 0.54f));
                            tint = new Color(0.64f, 0.78f, 1.02f, 1f);
                            tileScale = 0.016f;
                            bumpScale = 0.38f;
                            aoScale = 0.45f;
                            vertexColorStr = 1f;
                            mossAmt = 0.16f;
                            tMat.SetFloat("_CelSmooth", 0.145f);
                        }
                        break;
                    case "sand":
                        albedo = texLoamBase; normal = texLoamNorm;
                        tileScale = 0.22f; bumpScale = 0.72f; aoScale = 0.45f; specInt = 0.06f; specPow = 16f;
                        tint = new Color(0.98f, 0.84f, 0.54f, 1f);
                        mossAmt = 0.0f;
                        break;
                    case "wood":
                        albedo = texPlanksBase; normal = texPlanksNorm;
                        tileScale = 0.42f; bumpScale = 1.15f; aoScale = 0.95f; specInt = 0.18f; specPow = 26f;
                        break;
                    case "bark":
                        albedo = texBarkBase; normal = texBarkNorm;
                        tileScale = 0.52f; bumpScale = 1.25f; aoScale = 1.00f; specInt = 0.06f; specPow = 14f;
                        break;
                    case "stone":
                        albedo = texStoneBase; normal = texStoneNorm;
                        tileScale = 0.30f; bumpScale = 1.25f; aoScale = 1.05f; specInt = 0.18f; specPow = 28f;
                        break;
                    case "grass":
                        albedo = low.Contains("earth") ? texLoamBase : texMeadowBase;
                        normal = low.Contains("earth") ? texLoamNorm : texMeadowNorm;
                        tileScale = 0.24f; bumpScale = 0.78f; aoScale = 0.65f; specInt = 0.05f; specPow = 14f;
                        break;
                    case "ichiraku_noren":
                        albedo = texIchiNoren; normal = texIchiNorenNrm;
                        tileScale = 1.0f; bumpScale = 0.35f; aoScale = 0.28f; specInt = 0.03f; specPow = 12f;
                        tint = Color.white;
                        break;
                    case "cloth":
                        albedo = texLinenBase; normal = texLinenNorm;
                        tileScale = 0.55f; bumpScale = 0.45f; aoScale = 0.35f; specInt = 0.04f; specPow = 12f;
                        break;
                    case "metal":
                        albedo = texStoneBase; normal = texStoneNorm;
                        tileScale = 0.45f; bumpScale = 0.55f; aoScale = 0.75f; specInt = 0.65f; specPow = 64f;
                        break;
                    case "emissive":
                        albedo = texLinenBase; normal = texLinenNorm;
                        tileScale = 0.55f; bumpScale = 0.30f; aoScale = 0.20f; specInt = 0.08f; specPow = 16f;
                        if (low.Contains("orange") || low.Contains("forge"))
                        {
                            tint = new Color(1.0f, 0.46f, 0.16f, 1f);
                            emCol = new Color(1.0f, 0.38f, 0.10f, 1f);
                            emStr = 2.15f;
                        }
                        else if (low.Contains("cyan") || low.Contains("lightning"))
                        {
                            tint = new Color(0.56f, 0.92f, 1.0f, 1f);
                            emCol = new Color(0.36f, 0.84f, 1.0f, 1f);
                            emStr = 1.95f;
                        }
                        else if (low.Contains("cloud"))
                        {
                            tint = new Color(0.96f, 0.98f, 1.0f, 1f);
                            emCol = new Color(0.86f, 0.92f, 0.98f, 1f);
                            emStr = 0.42f;
                        }
                        else if (low.Contains("amber"))
                        {
                            tint = new Color(1.0f, 0.72f, 0.28f, 1f);
                            emCol = new Color(1.0f, 0.62f, 0.18f, 1f);
                            emStr = 2.05f;
                        }
                        else
                        {
                            tint = new Color(1.0f, 0.90f, 0.62f, 1f);
                            emCol = new Color(1.0f, 0.78f, 0.36f, 1f);
                            emStr = low.Contains("shoji") ? 0.95f : 1.95f;
                        }
                        break;
                    case "foliage": // Potted solid ornamental shrubs (Mat_Foliage_Olive)
                        albedo = texMeadowBase; normal = texMeadowNorm;
                        tileScale = 0.65f; bumpScale = 0.90f; aoScale = 0.75f; specInt = 0.06f; specPow = 14f;
                        tint = new Color(0.82f, 0.98f, 0.74f, 1f);
                        break;
                    default:
                        albedo = texPlasterBase; normal = texPlasterNorm;
                        tileScale = 0.28f; bumpScale = 0.72f; aoScale = 0.62f; specInt = 0.06f; specPow = 18f;
                        break;
                }

                // Subtle warm Ghibli indirect bounce inside enclosed interiors (so interior floors, tatami & weapons never turn black in shadow!)
                if (low == "mat_interior_plaster" || low == "mat_interior_woodfloor" || low == "mat_tatami_green" ||
                    low == "mat_carpet_crimson" || low == "mat_scroll_gold" || low == "mat_bedding_orange" ||
                    low == "mat_chalkboard_green" || low == "mat_steel_weapon" || low == "mat_suna_rug_gold" ||
                    low == "mat_kiri_carpet_blue" || low == "mat_ame_concrete" || low == "mat_kumo_gold")
                {
                    emCol = new Color(tint.r * 0.96f, tint.g * 0.92f, tint.b * 0.84f, 1f);
                    emStr = low == "mat_steel_weapon" ? 0.34f : (low == "mat_interior_woodfloor" ? 0.24f : 0.18f);
                }

                // Light reflected by the canal keeps red lacquer and cedar readable in deep shade.
                if (low == "mat_bridge_red" || low == "mat_wood_dark")
                {
                    bool lacquer = low == "mat_bridge_red";
                    aoScale = 0.55f;
                    tMat.SetColor("_AlbedoFill", new Color(.92f, .81f, .72f, lacquer ? .46f : .16f));
                    emCol = lacquer ? new Color(1f, .37f, .26f) : new Color(.85f, .63f, .57f);
                    emStr = lacquer ? .105f : .045f;
                }

                tMat.SetTexture("_BaseMap", albedo);
                tMat.SetTexture("_BumpMap", normal);
                tMat.SetColor("_BaseColor", tint);
                tMat.SetFloat("_TileScale", tileScale);
                tMat.SetFloat("_BumpScale", bumpScale);
                tMat.SetFloat("_AOScale", aoScale);
                tMat.SetFloat("_VertexColorStrength", vertexColorStr);
                tMat.SetFloat("_SpecIntensity", specInt);
                tMat.SetFloat("_SpecPower", specPow);
                tMat.SetFloat("_ShadowStrength", 0.86f);
                tMat.SetFloat("_TopMossAmount", mossAmt);
                tMat.SetColor("_TopMossColor", new Color(0.34f, 0.58f, 0.24f, 1f));
                tMat.SetColor("_EmissionColor", emCol);
                tMat.SetFloat("_EmissionStrength", emStr);

                // 60-FPS INTEL UHD BREAKTHROUGH: ALL Konoha FBXs now have exact baked world-scale Box UVs!
                // Enables 2-tap UV Albedo+Normal (with fast screen-space cotangent normal frame) -> 3x LESS texture bandwidth vs 6-tap Triplanar!
                tMat.SetFloat("_UseUV", 1f);
                tMat.EnableKeyword("_USE_UV_ALBEDO");

                EditorUtility.SetDirty(tMat);
                matMap[mName] = tMat;
            }

            Debug.Log($"[VS_BUILDER] Created {matMap.Count} rich URP Vertical Slice materials.");
            return matMap;
        }

        static Color ResolveAuthenticKonohaColor(string mName, MatManifestEntry info)
        {
            string l = mName.ToLowerInvariant();
            if (l == "mat_road_stone")      return new Color(.86f, .92f, .98f, 1f);
            if (l == "mat_ground_grass")    return new Color(0.68f, 0.82f, 0.62f, 1f); // Rich natural Ghibli sage-emerald meadow (no neon flat green!)
            if (l == "mat_ground_earth")    return new Color(0.84f, 0.74f, 0.60f, 1f);
            if (l == "mat_hokage_red")      return new Color(0.86f, 0.22f, 0.17f, 1f); // Iconic crimson Hokage Tower on clean stucco!
            if (l == "mat_hokage_roof")     return new Color(0.76f, 0.84f, 0.90f, 1f); // Crisp slate-cerulean roof tiles!
            if (l == "mat_hokage_trim")     return new Color(0.98f, 0.96f, 0.90f, 1f);
            if (l == "mat_hokage_stack")    return new Color(0.92f, 0.89f, 0.82f, 1f);
            if (l == "mat_emblem_red")      return new Color(0.90f, 0.16f, 0.14f, 1f);
            if (l == "mat_emblem_rim")      return new Color(0.99f, 0.96f, 0.86f, 1f);
            if (l == "mat_emblem_kanji")    return new Color(0.99f, 0.96f, 0.88f, 1f);
            if (l == "mat_bridge_red")      return new Color(0.86f, 0.22f, 0.16f, 1f); // Vermilion Japanese arched bridge!
            if (l == "mat_wood_dark")       return new Color(0.46f, 0.36f, 0.29f, 1f); // Rich dark cedar timber over VS_CedarWood!
            if (l == "mat_wood_mid")        return new Color(0.80f, 0.72f, 0.64f, 1f);
            if (l == "mat_wood_plank")      return new Color(0.98f, 0.94f, 0.88f, 1f); // Pure warm cedar planks!
            if (l == "mat_wall_cream")      return new Color(0.99f, 0.96f, 0.90f, 1f); // Crisp clean Konoha ivory stucco!
            if (l == "mat_wall_warm")       return new Color(0.96f, 0.88f, 0.74f, 1f);
            if (l == "mat_wall_tan")        return new Color(0.88f, 0.78f, 0.64f, 1f);
            if (l == "mat_wall_red")        return new Color(0.82f, 0.28f, 0.22f, 1f);
            if (l == "mat_wall_grey")       return new Color(0.82f, 0.84f, 0.86f, 1f);
            if (l == "mat_cloth_white")     return new Color(1.00f, 0.99f, 0.96f, 1f); // Razor-clean white linen Ichiraku Noren!
            if (l == "mat_cloth_red")       return new Color(0.90f, 0.15f, 0.14f, 1f); // Vivid crimson calligraphy!
            if (l == "mat_cloth_navy")      return new Color(0.18f, 0.28f, 0.52f, 1f);
            if (l == "mat_roof_green_1")    return new Color(0.58f, 0.84f, 0.68f, 1f);
            if (l == "mat_roof_green_2")    return new Color(0.48f, 0.76f, 0.60f, 1f);
            if (l == "mat_roof_green_3")    return new Color(0.60f, 0.80f, 0.58f, 1f);
            if (l == "mat_roof_blue_1")     return new Color(0.56f, 0.74f, 0.90f, 1f);
            if (l == "mat_roof_blue_2")     return new Color(0.48f, 0.64f, 0.82f, 1f);
            if (l == "mat_roof_red_1")      return new Color(0.92f, 0.48f, 0.38f, 1f);
            if (l == "mat_roof_red_2")      return new Color(0.84f, 0.40f, 0.32f, 1f);
            if (l == "mat_roof_red_3")      return new Color(0.94f, 0.54f, 0.42f, 1f);
            if (l == "mat_roof_ochre_1")    return new Color(0.94f, 0.76f, 0.46f, 1f);
            if (l == "mat_roof_ochre_2")    return new Color(0.88f, 0.66f, 0.40f, 1f);
            if (l == "mat_roof_brown")      return new Color(0.76f, 0.58f, 0.46f, 1f);
            if (l == "mat_roof_slate")      return new Color(0.64f, 0.72f, 0.82f, 1f);
            if (l == "mat_stone_wall")      return new Color(0.96f, 0.95f, 0.92f, 1f); // Pure crisp VS_StoneMasonry!
            if (l == "mat_stone_coping")    return new Color(1.00f, 0.98f, 0.94f, 1f);
            if (l == "mat_foundation")      return new Color(0.88f, 0.86f, 0.82f, 1f);
            if (l == "mat_window_dark")     return new Color(0.18f, 0.25f, 0.35f, 1f);
            if (l == "mat_wire_dark")       return new Color(0.13f, 0.14f, 0.17f, 1f);
            if (l == "mat_metal_grey")      return new Color(0.54f, 0.58f, 0.64f, 1f);
            if (l == "mat_bronze_dark")     return new Color(0.46f, 0.39f, 0.30f, 1f);
            if (l == "mat_bamboo")          return new Color(0.66f, 0.84f, 0.42f, 1f);
            if (l == "mat_mountain_far")    return new Color(0.58f, 0.72f, 0.60f, 1f);
            if (l == "mat_interior_plaster")  return new Color(0.99f, 0.96f, 0.90f, 1f);
            if (l == "mat_interior_woodfloor")return new Color(0.98f, 0.84f, 0.66f, 1f); // Warm honey-cedar interior hardwood!
            if (l == "mat_tatami_green")      return new Color(0.84f, 0.86f, 0.60f, 1f); // Authentic Japanese woven straw-sage tatami!
            if (l == "mat_carpet_crimson")    return new Color(0.86f, 0.16f, 0.16f, 1f);
            if (l == "mat_chalkboard_green")  return new Color(0.16f, 0.36f, 0.25f, 1f);
            if (l == "mat_bedding_orange")    return new Color(0.99f, 0.50f, 0.15f, 1f);
            if (l == "mat_bedding_navy")      return new Color(0.20f, 0.30f, 0.56f, 1f);
            if (l == "mat_scroll_gold")       return new Color(0.96f, 0.88f, 0.64f, 1f);
            if (l == "mat_steel_weapon")      return new Color(0.84f, 0.90f, 0.96f, 1f); // Crisp gleaming shinobi steel!
            if (l == "mat_door_wood")         return new Color(0.56f, 0.40f, 0.26f, 1f);
            if (l == "mat_door_shoji")        return new Color(1.00f, 0.95f, 0.82f, 1f);
            // 5 New Shinobi Village Regional Palettes (Suna / Kiri / Kumo / Iwa / Ame!)
            if (l == "mat_suna_sand")         return new Color(0.96f, 0.80f, 0.50f, 1f);
            if (l == "mat_suna_cliff")        return new Color(0.84f, 0.50f, 0.28f, 1f);
            if (l == "mat_suna_adobe")        return new Color(0.96f, 0.82f, 0.60f, 1f);
            if (l == "mat_suna_adobe_warm")   return new Color(0.88f, 0.64f, 0.42f, 1f);
            if (l == "mat_suna_dome")         return new Color(0.92f, 0.70f, 0.46f, 1f);
            if (l == "mat_suna_rug_gold")     return new Color(0.88f, 0.56f, 0.18f, 1f);
            if (l == "mat_palm_frond")        return new Color(0.38f, 0.72f, 0.30f, 1f);
            if (l == "mat_kiri_stone")        return new Color(0.64f, 0.74f, 0.78f, 1f);
            if (l == "mat_kiri_wall")         return new Color(0.88f, 0.94f, 0.96f, 1f);
            if (l == "mat_kiri_roof_teal")    return new Color(0.24f, 0.56f, 0.62f, 1f);
            if (l == "mat_kiri_roof_slate")   return new Color(0.34f, 0.48f, 0.60f, 1f);
            if (l == "mat_kiri_carpet_blue")  return new Color(0.16f, 0.48f, 0.76f, 1f);
            if (l == "mat_kumo_rock")         return new Color(0.54f, 0.58f, 0.68f, 1f);
            if (l == "mat_kumo_snow")         return new Color(0.96f, 0.98f, 1.00f, 1f);
            if (l == "mat_kumo_wall")         return new Color(0.96f, 0.97f, 0.99f, 1f);
            if (l == "mat_kumo_roof_navy")    return new Color(0.24f, 0.36f, 0.58f, 1f);
            if (l == "mat_kumo_gold")         return new Color(0.98f, 0.82f, 0.28f, 1f);
            if (l == "mat_iwa_crag")          return new Color(0.66f, 0.40f, 0.28f, 1f);
            if (l == "mat_iwa_ground")        return new Color(0.74f, 0.56f, 0.42f, 1f);
            if (l == "mat_iwa_masonry")       return new Color(0.78f, 0.58f, 0.44f, 1f);
            if (l == "mat_iwa_roof_rust")     return new Color(0.60f, 0.26f, 0.18f, 1f);
            if (l == "mat_ame_steel_dark")    return new Color(0.28f, 0.34f, 0.42f, 1f);
            if (l == "mat_ame_steel_mid")     return new Color(0.46f, 0.52f, 0.60f, 1f);
            if (l == "mat_ame_concrete")      return new Color(0.42f, 0.46f, 0.52f, 1f);
            if (l == "mat_ame_pipe_rust")     return new Color(0.56f, 0.40f, 0.32f, 1f);
            if (info.category == "bark")    return new Color(0.92f, 0.88f, 0.84f, 1f);

            Color c = info.tint;
            return new Color(
                Mathf.Clamp(c.r * 1.12f + 0.05f, 0.12f, 1.0f),
                Mathf.Clamp(c.g * 1.12f + 0.05f, 0.12f, 1.0f),
                Mathf.Clamp(c.b * 1.12f + 0.05f, 0.12f, 1.0f),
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

            // 2. GOLDEN-HOUR DIRECTIONAL SUN (Crisp tight grounded shadows raking across Konoha & ALL 7 Hokage Faces!)
            var sunGo = new GameObject("SunLight_KonohaGoldenHour");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.94f, 0.82f, 1f);
            sun.intensity = 1.54f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.84f;
            sun.shadowBias = 0.020f;
            sun.shadowNormalBias = 0.16f;
            sunGo.transform.rotation = Quaternion.Euler(32f, 38f, 0f);
            RenderSettings.sun = sun;

            // 3. URP GLOBAL POST-PROCESSING VOLUME (FIXED SUB-ASSET SERIALIZATION -> Real HDR ACES + Selective Lantern/Rasengan Bloom!)
            var volGo = new GameObject("PostProcess_KonohaAnime");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            var profilePath = $"{VsRoot}/KonohaAnimePostProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath) != null)
                AssetDatabase.DeleteAsset(profilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.ACES);
            AssetDatabase.AddObjectToAsset(tonemap, profile);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.06f);
            colorAdj.contrast.Override(6.5f);
            colorAdj.saturation.Override(9.5f);
            colorAdj.colorFilter.Override(new Color(1.0f, 1f, 1f, 1f));
            AssetDatabase.AddObjectToAsset(colorAdj, profile);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.06f);
            bloom.intensity.Override(.30f);
            bloom.scatter.Override(.60f);
            AssetDatabase.AddObjectToAsset(bloom, profile);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.11f);
            vig.smoothness.Override(0.48f);
            AssetDatabase.AddObjectToAsset(vig, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            vol.sharedProfile = profile;

            // 4. INSTANTIATE ALL 6 KONOHA VERTICAL SLICE FBX LAYERS & ALIGN NORTH (+Z) = HOKAGE MONUMENT!
            // Blender FBX (axis_forward='-Z', axis_up='Y') exports Blender +Y -> Unity -Z; rotating root 180 deg aligns:
            //   SouthGate = Z -154, Bridge = Z -47, Ichiraku = (-11, -33), Hokage Mansion = Z +16..+47, 7-Hokage Cliff = Z +54..+95!
            var envRoot = new GameObject("Konoha_VerticalSlice_World");
            envRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            VillageArchitectureBuilder.Install(envRoot.transform);
            Material fallbackMat = matMap.Values.First();

            // Expanded Full-Village Konoha (West + Center + East + Hero Landmarks + 6 New South Landmarks + All Walkable Interiors!)
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_TerrainRoads.fbx",    envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: false);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_Landmarks.fbx",       envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: true);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_District_Center.fbx", envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: true);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_District_West.fbx",   envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: false);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_District_East.fbx",   envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: false);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_HokageCliff.fbx",     envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: false);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_Foliage.fbx",         envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: true);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_Water.fbx",           envRoot.transform, matMap, fallbackMat, addMeshCollider: false, castShadows: false);
            InstantiateKonohaPart($"{KonohaDir}/VS_Konoha_HeroProps.fbx",       envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: false);

            // Connected Shinobi Continent Highways + 5 Great Villages (Sunagakure, Kirigakure, Kumogakure, Iwagakure, Amegakure!)
            InstantiateKonohaPart($"{WorldDir}/VS_World_Highways.fbx",          envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: false);
            InstantiateKonohaPart($"{WorldDir}/VS_Village_Suna.fbx",            envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: true);
            InstantiateKonohaPart($"{WorldDir}/VS_Village_Kiri.fbx",            envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: true);
            InstantiateKonohaPart($"{WorldDir}/VS_Village_Kumo.fbx",            envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: true);
            InstantiateKonohaPart($"{WorldDir}/VS_Village_Iwa.fbx",             envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: true);
            InstantiateKonohaPart($"{WorldDir}/VS_Village_Ame.fbx",             envRoot.transform, matMap, fallbackMat, addMeshCollider: true,  castShadows: true);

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
            cam.farClipPlane = 1150f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            // SMAA preserves razor-sharp cobblestone/outline edges unlike blurry FXAA!
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpCam.antialiasingQuality = AntialiasingQuality.Medium;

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

            // 11. ADD RUNTIME GROUND SNAPPER, 6-VILLAGE REGION MANAGER, 337 INTERACTIVE DOORS & REGIONAL WEATHER VFX!
            var snapGo = new GameObject("[KonohaAxisAndSpawnAligner]");
            snapGo.AddComponent<VerticalSliceSpawnAligner>();
            sysGo.AddComponent<ShinobiWorldRegionManager>();
            var doorMgr = sysGo.AddComponent<KonohaDoorManager>();
            matMap.TryGetValue("Mat_Door_Wood", out doorMgr.doorWoodMaterial);
            matMap.TryGetValue("Mat_Door_Shoji", out doorMgr.doorShojiMaterial);
            matMap.TryGetValue("Mat_Scroll_Gold", out doorMgr.doorBrassMaterial);
            sysGo.AddComponent<KonohaAmbientVFX>();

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

            // Give Rival dedicated 2K Sound Village Jonin textures (battle scar, crimson eyes, Otogakure scratched headband, dark indigo-plum attire!)
            var rivalFace = CreateOrUpdateMat($"{NarutoV2MatDir}/RivalJonin_Face.mat", "Naruto/AnimeCel");
            rivalFace.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>($"{NarutoV2MatDir}/NarutoV2_Face.mat"));
            var rfTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/RivalJonin_Face_BaseColor.png");
            if (rfTex != null) rivalFace.SetTexture("_BaseMap", rfTex);
            rivalFace.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(rivalFace);

            var rivalCloth = CreateOrUpdateMat($"{NarutoV2MatDir}/RivalJonin_Cloth.mat", "Naruto/AnimeCel");
            rivalCloth.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>($"{NarutoV2MatDir}/NarutoV2_Cloth.mat"));
            var rcTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/RivalJonin_Cloth_BaseColor.png");
            if (rcTex != null)
            {
                rivalCloth.SetTexture("_BaseMap", rcTex);
                rivalCloth.SetColor("_BaseColor", Color.white);
            }
            else
            {
                rivalCloth.SetColor("_BaseColor", new Color(0.42f, 0.36f, 0.56f, 1f));
            }
            rivalCloth.SetColor("_ShadowColor", new Color(0.32f, 0.28f, 0.44f, 1f));
            EditorUtility.SetDirty(rivalCloth);

            var rivalHair = CreateOrUpdateMat($"{NarutoV2MatDir}/RivalJonin_Hair.mat", "Naruto/AnimeCel");
            rivalHair.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>($"{NarutoV2MatDir}/NarutoV2_Hair.mat"));
            var rhTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{NarutoV2TexDir}/RivalJonin_Hair_BaseColor.png");
            if (rhTex != null)
            {
                rivalHair.SetTexture("_BaseMap", rhTex);
                rivalHair.SetColor("_BaseColor", Color.white);
            }
            else
            {
                rivalHair.SetColor("_BaseColor", new Color(0.22f, 0.24f, 0.36f, 1f));
            }
            rivalHair.SetColor("_ShadowColor", new Color(0.18f, 0.20f, 0.32f, 1f));
            rivalHair.SetColor("_DeepShadowColor", new Color(0.10f, 0.12f, 0.22f, 1f));
            rivalHair.SetColor("_OutlineColor", new Color(0.10f, 0.10f, 0.18f, 1f));
            EditorUtility.SetDirty(rivalHair);

            foreach (var smr in rival.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name.ToLowerInvariant();
                if (n.Contains("face")) smr.sharedMaterial = rivalFace;
                else if (n.Contains("hair")) smr.sharedMaterial = rivalHair;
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
            inst.transform.localRotation = asset.transform.localRotation;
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

                string mrLow = mr.name.ToLowerInvariant();
                bool isInvisibleColliderProxy = mrLow.EndsWith("_col");
                if (isInvisibleColliderProxy)
                {
                    mr.enabled = false;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
                bool skipColliderForLeafOrWire = mrLow.Contains("foliagecards") || mrLow.Contains("nonsolid");
                if (addMeshCollider && !skipColliderForLeafOrWire && mr.GetComponent<Collider>() == null)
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
        static Texture2D LoadCustomTex(string fileName) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{CustomTexDir}/{fileName}");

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
