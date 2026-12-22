using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NarutoGame.Characters;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Gate 1 Automated Unity Importer & Prefab/Scene/Build Pipeline for Hero Naruto (166cm).
    /// Configures Humanoid rig (all 52 bones + 30 fingers), 18 animation clips, BC7 textures,
    /// AnimeCel SDF materials, LODGroup, 1-sided/2-sided shadows, Showcase Scene, and Win64 Build.
    /// </summary>
    public static class Gate1HeroNarutoImporter
    {
        const string HeroDir = "Assets/Game/Characters/NarutoHero";
        const string FbxPath = "Assets/Game/Characters/NarutoHero/Naruto_Hero.fbx";
        const string TexDir  = "Assets/Game/Characters/NarutoHero/Textures";
        const string MatDir  = "Assets/Game/Characters/NarutoHero/Materials";
        const string PrefabPath = "Assets/Game/Characters/NarutoHero/NarutoHero.prefab";
        const string ControllerPath = "Assets/Game/Characters/NarutoHero/NarutoHero.controller";
        const string ShowcaseScenePath = "Assets/Game/Scenes/Gate1_NarutoHeroShowcase.unity";

        static readonly HashSet<string> LoopClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "Walk", "Run", "Fall", "Climb", "Swim"
        };

        [MenuItem("Tools/Naruto/Gate 1 - Import Hero Naruto, Build Prefab & Win64 Verify Build")]
        public static void ImportAndBuildGate1Win64()
        {
            ImportAndSetupHeroNaruto();
            BuildGate1VerifyWin64();
        }

        [MenuItem("Tools/Naruto/Gate 1 - Import Hero Naruto & Create Showcase Scene")]
        public static void ImportAndSetupHeroNaruto()
        {
            Debug.Log("[GATE1] === Importing & Configuring Hero Naruto (166cm) ===");
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory("Assets/Game/Scenes");

            // 1. Configure BC7 Texture Import Settings (sRGB BaseColor, Linear SDF & ILM)
            ConfigureTextures();

            // 2. Configure FBX as Unity Humanoid with all 18 animation clips
            ConfigureFbxHumanoidAndClips();

            // 3. Create 3 Naruto/AnimeCel Materials (Face SDF, Hair Sheen, Cloth) + 2 VFX Materials (serialized so BuildPipeline NEVER strips them!)
            var matFace     = CreateOrUpdateFaceMaterial();
            var matHair     = CreateOrUpdateHairMaterial();
            var matCloth    = CreateOrUpdateClothMaterial();
            var matRasengan = CreateOrUpdateRasenganVfxMaterial();
            var matSmoke    = CreateOrUpdateSmokeVfxMaterial();

            // 4. Create 18-state AnimatorController from imported clips
            var controller = CreateAnimatorController();

            // 5. Build NarutoHero.prefab with LODGroup, 1-sided/2-sided shadows, Controller & VFX
            var prefab = BuildHeroPrefab(matFace, matHair, matCloth, matRasengan, matSmoke, controller);

            // 6. Create dedicated Showcase Scene with clean Konoha street + sunlight + MainCamera
            CreateShowcaseScene(prefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GATE1] Hero Naruto setup complete!");
        }

        static void ConfigureTextures()
        {
            var texFiles = Directory.GetFiles(TexDir, "*.png");
            foreach (var full in texFiles)
            {
                string assetPath = full.Replace('\\', '/');
                var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti == null) continue;

                bool isLinear = assetPath.EndsWith("_ILM.png", StringComparison.OrdinalIgnoreCase)
                             || assetPath.EndsWith("_SDF.png", StringComparison.OrdinalIgnoreCase);

                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = !isLinear;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.anisoLevel = 4;

                var win = ti.GetPlatformTextureSettings("Standalone");
                win.overridden = true;
                win.maxTextureSize = assetPath.Contains("SDF") ? 512 : (assetPath.Contains("Hair") ? 1024 : 2048);
                win.format = TextureImporterFormat.BC7;
                win.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(win);

                ti.SaveAndReimport();
            }
            Debug.Log($"[GATE1] Configured {texFiles.Length} BC7 Hero Naruto textures.");
        }

        static void ConfigureFbxHumanoidAndClips()
        {
            var mi = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (mi == null)
                throw new InvalidOperationException($"FBX not found at {FbxPath}");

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

            // Configure all default animation takes cleanly (strip Armature| prefix if present)
            var defaultClips = mi.defaultClipAnimations;
            if (defaultClips != null && defaultClips.Length > 0)
            {
                var configured = new List<ModelImporterClipAnimation>();
                foreach (var src in defaultClips)
                {
                    string cleanName = src.name;
                    int bar = cleanName.LastIndexOf('|');
                    if (bar >= 0) cleanName = cleanName.Substring(bar + 1);
                    // Ignore Blender's stray rest strip if any
                    if (string.IsNullOrWhiteSpace(cleanName)) continue;

                    src.name = cleanName;
                    bool shouldLoop = LoopClips.Contains(cleanName);
                    src.loopTime = shouldLoop;
                    src.loopPose = shouldLoop;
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
            Debug.Log($"[GATE1] Imported Humanoid FBX with {mi.clipAnimations.Length} animation clips.");
        }

        static Material CreateOrUpdateMaterial(string path, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
                throw new InvalidOperationException($"Shader not found: {shaderName}");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            return mat;
        }

        static Material CreateOrUpdateFaceMaterial()
        {
            var mat = CreateOrUpdateMaterial($"{MatDir}/NarutoHero_Face.mat", "Naruto/AnimeCel");
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/Naruto_Face_BaseColor.png"));
            mat.SetTexture("_ILMMap",  AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/Naruto_Face_ILM.png"));
            mat.SetTexture("_FaceSDFMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/Naruto_Face_SDF.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_ShadowColor", new Color(0.84f, 0.69f, 0.67f, 1f));
            mat.SetColor("_DeepShadowColor", new Color(0.73f, 0.56f, 0.57f, 1f));
            mat.SetFloat("_IsFace", 1f);
            mat.EnableKeyword("_FACE_SDF_ON");
            mat.DisableKeyword("_HAIR_SHEEN_ON");
            mat.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            mat.SetFloat("_UseBakedNormals", 1f);
            mat.SetFloat("_FaceSDFSmooth", 0.045f);
            mat.SetFloat("_OutlineWidth", 1.35f);
            mat.SetColor("_OutlineColor", new Color(0.32f, 0.18f, 0.18f, 1f));
            mat.SetFloat("_RimIntensity", 0.18f);
            mat.SetFloat("_SpecIntensity", 0.25f);
            mat.SetFloat("_Cull", 2f);       // Back-face culled watertight head
            mat.SetFloat("_ShadowCull", 2f); // One-sided shadows!
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material CreateOrUpdateHairMaterial()
        {
            var mat = CreateOrUpdateMaterial($"{MatDir}/NarutoHero_Hair.mat", "Naruto/AnimeCel");
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/Naruto_Hair_BaseColor.png"));
            mat.SetTexture("_ILMMap",  AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/Naruto_Hair_ILM.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_ShadowColor", new Color(0.82f, 0.67f, 0.50f, 1f));
            mat.SetColor("_DeepShadowColor", new Color(0.68f, 0.48f, 0.34f, 1f));
            mat.SetFloat("_IsHair", 1f);
            mat.EnableKeyword("_HAIR_SHEEN_ON");
            mat.DisableKeyword("_FACE_SDF_ON");
            mat.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            mat.SetFloat("_UseBakedNormals", 1f);
            mat.SetFloat("_HairSheenIntensity", 0.48f);
            mat.SetFloat("_OutlineWidth", 1.65f);
            mat.SetColor("_OutlineColor", new Color(0.34f, 0.20f, 0.10f, 1f));
            mat.SetFloat("_RimIntensity", 0.34f);
            mat.SetFloat("_Cull", 0f);       // Double-sided hair locks
            mat.SetFloat("_ShadowCull", 0f); // Hair thin blades keep 2-sided shadows
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material CreateOrUpdateClothMaterial()
        {
            var mat = CreateOrUpdateMaterial($"{MatDir}/NarutoHero_Cloth.mat", "Naruto/AnimeCel");
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/Naruto_Cloth_BaseColor.png"));
            mat.SetTexture("_ILMMap",  AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/Naruto_Cloth_ILM.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_ShadowColor", new Color(0.75f, 0.66f, 0.78f, 1f));
            mat.SetColor("_DeepShadowColor", new Color(0.58f, 0.49f, 0.64f, 1f));
            mat.DisableKeyword("_FACE_SDF_ON");
            mat.DisableKeyword("_HAIR_SHEEN_ON");
            mat.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            mat.SetFloat("_UseBakedNormals", 1f);
            mat.SetFloat("_OutlineWidth", 1.60f);
            mat.SetColor("_OutlineColor", new Color(0.22f, 0.14f, 0.20f, 1f));
            mat.SetFloat("_SpecIntensity", 0.72f);
            mat.SetFloat("_RimIntensity", 0.28f);
            mat.SetFloat("_Cull", 0f);       // Keeps jacket open collar & headband cloth tails visible from inside
            mat.SetFloat("_ShadowCull", 2f); // One-sided shadow casting by default!
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material CreateOrUpdateRasenganVfxMaterial()
        {
            var mat = CreateOrUpdateMaterial($"{MatDir}/NarutoHero_RasenganVFX.mat", "Naruto/ChakraVFX");
            mat.SetColor("_CoreColor", new Color(0.88f, 0.98f, 1.0f, 1.0f));
            mat.SetColor("_RimColor", new Color(0.14f, 0.72f, 1.0f, 1.0f));
            mat.SetFloat("_SwirlFreq", 14f);
            mat.SetFloat("_SwirlSpeed", 11f);
            mat.SetFloat("_Alpha", 0.92f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material CreateOrUpdateSmokeVfxMaterial()
        {
            var mat = CreateOrUpdateMaterial($"{MatDir}/NarutoHero_SmokeVFX.mat", "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", new Color(0.95f, 0.97f, 1.0f, 1.0f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static AnimatorController CreateAnimatorController()
        {
            if (File.Exists(ControllerPath))
                AssetDatabase.DeleteAsset(ControllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = controller.layers[0].stateMachine;

            var allAssets = AssetDatabase.LoadAllAssetsAtPath(FbxPath);
            var clips = allAssets.OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.name)
                .ToList();

            AnimatorState idleState = null;
            int idx = 0;
            foreach (var clip in clips)
            {
                var st = sm.AddState(clip.name, new Vector3(260 + (idx % 4) * 210, 40 + (idx / 4) * 65, 0));
                st.motion = clip;
                if (string.Equals(clip.name, "Idle", StringComparison.OrdinalIgnoreCase))
                    idleState = st;
                idx++;
            }

            if (idleState != null)
                sm.defaultState = idleState;

            EditorUtility.SetDirty(controller);
            Debug.Log($"[GATE1] Created AnimatorController with {clips.Count} animation states.");
            return controller;
        }

        static GameObject BuildHeroPrefab(Material matFace, Material matHair, Material matCloth, Material matRasengan, Material matSmoke, AnimatorController controller)
        {
            var fbxModel = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxModel == null)
                throw new InvalidOperationException($"Failed to load FBX model at {FbxPath}");

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxModel);
            instance.name = "NarutoHero";

            try
            {
                var lod0Rends = new List<Renderer>();
                var lod1Rends = new List<Renderer>();
                var lod2Rends = new List<Renderer>();
                var faceSmrs = new List<SkinnedMeshRenderer>();

                foreach (var smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = false;
                    if (smr.name.StartsWith("Face", StringComparison.OrdinalIgnoreCase))
                    {
                        smr.sharedMaterial = matFace;
                        smr.shadowCastingMode = ShadowCastingMode.On;
                        faceSmrs.Add(smr);
                    }
                    else if (smr.name.StartsWith("Hair", StringComparison.OrdinalIgnoreCase))
                    {
                        smr.sharedMaterial = matHair;
                        smr.shadowCastingMode = ShadowCastingMode.TwoSided; // Thin hair spikes only
                    }
                    else
                    {
                        smr.sharedMaterial = matCloth;
                        smr.shadowCastingMode = ShadowCastingMode.On; // 1-sided shadows
                    }

                    if (smr.name.EndsWith("_LOD0", StringComparison.OrdinalIgnoreCase)) lod0Rends.Add(smr);
                    else if (smr.name.EndsWith("_LOD1", StringComparison.OrdinalIgnoreCase)) lod1Rends.Add(smr);
                    else if (smr.name.EndsWith("_LOD2", StringComparison.OrdinalIgnoreCase)) lod2Rends.Add(smr);
                }

                // Configure LODGroup (36% / 14% / 2%)
                var lodGroup = instance.GetComponent<LODGroup>() ?? instance.AddComponent<LODGroup>();
                lodGroup.SetLODs(new[]
                {
                    new LOD(0.36f, lod0Rends.ToArray()),
                    new LOD(0.14f, lod1Rends.ToArray()),
                    new LOD(0.02f, lod2Rends.ToArray()),
                });
                lodGroup.RecalculateBounds();

                var animator = instance.GetComponent<Animator>() ?? instance.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                var vfx = instance.AddComponent<NarutoHeroVFX>();
                vfx.chakraMaterial = matRasengan;
                vfx.smokeMaterial = matSmoke;
                var ctrl = instance.AddComponent<NarutoHeroController>();
                ctrl.heroId = "naruto_shippuden";
                ctrl.displayName = "Uzumaki Naruto (Shippuden 166cm)";
                ctrl.heightMeters = 1.66f;
                ctrl.faceRenderers = faceSmrs.ToArray();
                ctrl.vfx = vfx;
                ctrl.headBone = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

                var prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
                Debug.Log($"[GATE1] Saved Hero Prefab: {PrefabPath} (LOD0={lod0Rends.Count}, LOD1={lod1Rends.Count}, LOD2={lod2Rends.Count})");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        static void CreateShowcaseScene(GameObject heroPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.80f, 0.88f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.53f, 0.56f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.34f, 0.32f, 1f);

            // Afternoon anime directional sunlight
            var sunGo = new GameObject("SunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.91f);
            sun.intensity = 1.18f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(38f, 145f, 0f);
            RenderSettings.sun = sun;

            // Clean Konoha Street stage (optimized Leaf/StreetLit + 1-sided shadows)
            var streetFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Shared/KonohaStreet.fbx");
            var streetMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Shared/StreetPaint.mat");
            if (streetFbx != null)
            {
                var street = (GameObject)PrefabUtility.InstantiatePrefab(streetFbx);
                street.name = "KonohaStreet";
                foreach (var mr in street.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (streetMat != null) mr.sharedMaterial = streetMat;
                    bool flatGround = mr.name == "Land" || mr.name == "Avenue" || mr.name == "Canal";
                    mr.shadowCastingMode = flatGround ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
            }

            // Place Hero Naruto on Konoha Main Street facing camera (+Z)
            var heroObj = (GameObject)PrefabUtility.InstantiatePrefab(heroPrefab);
            heroObj.name = "NarutoHero";
            heroObj.transform.position = new Vector3(0f, 0.145f, 26.0f);
            heroObj.transform.rotation = Quaternion.identity;

            // Main Camera with URP data & AudioListener
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.68f, 0.83f, 0.95f, 1f);
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 240f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.transform.position = new Vector3(1.55f, 1.12f, 28.85f);
            camGo.transform.LookAt(new Vector3(0f, 0.98f, 26.0f));

            EditorSceneManager.SaveScene(scene, ShowcaseScenePath);
            Debug.Log($"[GATE1] Saved Showcase Scene: {ShowcaseScenePath}");

            // Add Showcase Scene to EditorBuildSettings cleanly
            var buildScenes = EditorBuildSettings.scenes.ToList();
            if (!buildScenes.Any(s => s.path == ShowcaseScenePath))
            {
                buildScenes.Add(new EditorBuildSettingsScene(ShowcaseScenePath, true));
                EditorBuildSettings.scenes = buildScenes.ToArray();
            }
        }

        public static void BuildGate1VerifyWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();

            string outPath = "Builds/Gate1_HeroVerify_Dev/Naruto_Gate1_Verify.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ShowcaseScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            Debug.Log($"[GATE1_BUILD] Building {outPath}...");
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"Gate 1 Verify build failed: {rep.summary.result}, errors={rep.summary.totalErrors}");
            Debug.Log($"[GATE1_BUILD] Succeeded: {outPath} ({rep.summary.totalSize / (1024f * 1024f):F1} MB in {rep.summary.totalTime.TotalSeconds:F1}s, warnings={rep.summary.totalWarnings})");
        }
    }
}
