using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NarutoGame.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Gate 0 Performance Setup, Quality Tier Generator (Low / Medium / High),
    /// Shadow/Material Optimizer, and Windows64 Benchmark Builder.
    /// </summary>
    public static class Gate0PerfTools
    {
        const string SourceUrpPath = "Assets/Characters/Shared/VillageURP.asset";
        const string PresetsDir = "Assets/Game/Rendering/Presets";
        const string ResourcesDir = "Assets/Game/Resources";
        const string LowUrpPath = "Assets/Game/Rendering/Presets/URP_Low.asset";
        const string MediumUrpPath = "Assets/Game/Rendering/Presets/URP_Medium.asset";
        const string HighUrpPath = "Assets/Game/Rendering/Presets/URP_High.asset";
        const string QualityConfigPath = "Assets/Game/Resources/GraphicsQualityConfig.asset";
        const string StreetMaterialPath = "Assets/Characters/Shared/StreetPaint.mat";

        static readonly string[] BenchmarkScenes =
        {
            "Assets/Characters/Naruto/Konoha_Naruto.unity",
            "Assets/Characters/Shared/Team7.unity",
            "Assets/Characters/Shared/Konoha11.unity"
        };

        static readonly string[] TwoSidedClothHairKeywords =
        {
            "Crown", "Hair", "Mantle", "Cloak", "Cape", "Coat", "Scarf", "Ribbon", "Wing", "Tail"
        };

        static readonly string[] NonShadowCastingStreetNames =
        {
            "Land", "Avenue", "Canal"
        };

        [MenuItem("Tools/Naruto/Gate 0 Perf - Build Baseline Windows64 (Dev Benchmark)")]
        public static void BuildBaselineDevWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();
            BuildWin64("Builds/Gate0_Baseline_Dev/Naruto_Baseline.exe", BuildOptions.Development);
        }

        [MenuItem("Tools/Naruto/Gate 0 Perf - 1. Apply Quality Tiers & Optimizations")]
        public static void ApplyGate0Optimizations()
        {
            Debug.Log("[GATE0_OPT] === Starting Gate 0 Performance Optimization Setup ===");
            Directory.CreateDirectory(PresetsDir);
            Directory.CreateDirectory(ResourcesDir);

            // 1. Create 3 URP Pipeline Assets (Low / Medium / High) cloned from VillageURP
            // Proven on Intel UHD: RenderScale=1.00 + MSAA=1x skips URP offscreen FinalBlit pass (+48% FPS vs 0.85!).
            var urpLow = CreateOrUpdateUrpPreset(
                LowUrpPath,
                msaa: 1,
                renderScale: 1.0f,
                shadowDistance: 50f,
                shadowCascades: 1,
                shadowRes: 1024,
                softShadows: false,
                softShadowQuality: 0,
                requireDepthTex: false,
                lodCrossFade: false,
                addLightsLimit: 2);

            var urpMedium = CreateOrUpdateUrpPreset(
                MediumUrpPath,
                msaa: 2,
                renderScale: 1.0f,
                shadowDistance: 70f,
                shadowCascades: 2,
                shadowRes: 2048,
                softShadows: true,
                softShadowQuality: 1,
                requireDepthTex: false,
                lodCrossFade: true,
                addLightsLimit: 4);

            var urpHigh = CreateOrUpdateUrpPreset(
                HighUrpPath,
                msaa: 4,
                renderScale: 1.0f,
                shadowDistance: 110f,
                shadowCascades: 4,
                shadowRes: 2048,
                softShadows: true,
                softShadowQuality: 2,
                requireDepthTex: false,
                lodCrossFade: true,
                addLightsLimit: 4);

            // Also turn off unused RequireDepthTexture on legacy VillageURP.asset
            var legacyUrp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SourceUrpPath);
            if (legacyUrp != null)
            {
                var soLegacy = new SerializedObject(legacyUrp);
                SetIntProp(soLegacy, "m_RequireDepthTexture", 0);
                SetIntProp(soLegacy, "m_RequireOpaqueTexture", 0);
                soLegacy.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(legacyUrp);
            }

            // 2. Create/Update GraphicsQualityConfig ScriptableObject in Resources
            CreateOrUpdateQualityConfig(urpLow, urpMedium, urpHigh);

            // 3. Configure QualitySettings.asset to 3 clean tiers: Low / Medium / High
            ConfigureQualitySettingsAsset(urpLow, urpMedium, urpHigh);

            // Set GraphicsSettings fallback pipeline to Medium (each Quality level overrides explicitly)
            GraphicsSettings.defaultRenderPipeline = urpMedium;

            // 4. Optimize StreetPaint.mat -> Leaf/StreetLit (no Contour pass, 1-sided shadows, SRP Batcher + Instancing)
            OptimizeStreetMaterial();

            // 5. Audit & optimize ShadowCastingMode across all 49 Character Prefabs
            int prefabsUpdated = OptimizeCharacterPrefabShadows();

            // 6. Audit & optimize ShadowCastingMode on KonohaStreet across all showcase scenes
            int scenesUpdated = OptimizeShowcaseSceneStreetShadows();

            // 7. Enable FrameTimingStats for real CPU/GPU frame time reporting in standalone builds
            PlayerSettings.enableFrameTimingStats = true;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[GATE0_OPT] Complete! URP presets created (Low/Medium/High), QualitySettings updated (3 tiers), StreetPaint -> Leaf/StreetLit, prefabsUpdated={prefabsUpdated}, scenesUpdated={scenesUpdated}.");
        }

        [MenuItem("Tools/Naruto/Gate 0 Perf - 2. Apply Optimizations & Build Win64 (Dev + Release)")]
        public static void ApplyAndBuildOptimizedWin64()
        {
            ApplyGate0Optimizations();
            BuildOptimizedWin64All();
        }

        [MenuItem("Tools/Naruto/Gate 0 Perf - Build Optimized Windows64 (Dev + Release)")]
        public static void BuildOptimizedWin64All()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();

            BuildWin64("Builds/Gate0_Optimized_Dev/Naruto_Gate0_Dev.exe", BuildOptions.Development);
            BuildWin64("Builds/Gate0_Optimized_Release/Naruto_Gate0.exe", BuildOptions.None);
        }

        static UniversalRenderPipelineAsset CreateOrUpdateUrpPreset(
            string targetPath,
            int msaa,
            float renderScale,
            float shadowDistance,
            int shadowCascades,
            int shadowRes,
            bool softShadows,
            int softShadowQuality,
            bool requireDepthTex,
            bool lodCrossFade,
            int addLightsLimit)
        {
            if (!File.Exists(targetPath))
            {
                if (!AssetDatabase.CopyAsset(SourceUrpPath, targetPath))
                    throw new InvalidOperationException($"Failed to copy {SourceUrpPath} to {targetPath}");
            }

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(targetPath);
            if (asset == null)
                throw new InvalidOperationException($"Failed to load URP asset at {targetPath}");

            var so = new SerializedObject(asset);
            SetIntProp(so, "m_MSAA", msaa);
            SetFloatProp(so, "m_RenderScale", renderScale);
            SetFloatProp(so, "m_ShadowDistance", shadowDistance);
            SetIntProp(so, "m_ShadowCascadeCount", shadowCascades);
            SetIntProp(so, "m_MainLightShadowmapResolution", shadowRes);
            SetIntProp(so, "m_SoftShadowsSupported", softShadows ? 1 : 0);
            SetIntProp(so, "m_SoftShadowQuality", softShadowQuality);
            SetIntProp(so, "m_RequireDepthTexture", requireDepthTex ? 1 : 0);
            SetIntProp(so, "m_RequireOpaqueTexture", 0);
            SetIntProp(so, "m_SupportsHDR", 0);
            SetIntProp(so, "m_UseSRPBatcher", 1);
            SetIntProp(so, "m_EnableLODCrossFade", lodCrossFade ? 1 : 0);
            SetIntProp(so, "m_AdditionalLightsPerObjectLimit", addLightsLimit);
            SetIntProp(so, "m_AdditionalLightShadowsSupported", 0);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(asset);
            Debug.Log($"[GATE0_OPT] Configured {targetPath}: MSAA={msaa}x, Scale={renderScale:F2}, ShadowDist={shadowDistance}m, Cascades={shadowCascades}, ShadowRes={shadowRes}, SoftShadows={softShadows}, DepthTex={requireDepthTex}");
            return asset;
        }

        static void CreateOrUpdateQualityConfig(
            UniversalRenderPipelineAsset urpLow,
            UniversalRenderPipelineAsset urpMedium,
            UniversalRenderPipelineAsset urpHigh)
        {
            var config = AssetDatabase.LoadAssetAtPath<GraphicsQualityConfig>(QualityConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GraphicsQualityConfig>();
                AssetDatabase.CreateAsset(config, QualityConfigPath);
            }

            config.defaultTier = GraphicsQualityTier.Low;
            config.presets = new[]
            {
                new QualityTierPreset
                {
                    tier = GraphicsQualityTier.Low,
                    displayNameVi = "Thấp",
                    descriptionVi = "Tối ưu cho Intel UHD / GPU tích hợp: MSAA Tắt, Render Scale 100% (bỏ FinalBlit), bóng 1 mặt 50m (1 cascade, 1024px).",
                    pipelineAsset = urpLow,
                    defaultRenderScale = 1.0f,
                    msaaSamples = 1,
                    shadowDistance = 50f,
                    shadowCascades = 1,
                    shadowMapResolution = 1024,
                    softShadows = false,
                    enableCharacterOutline = true,
                    defaultVSync = false,
                    lodBias = 0.85f
                },
                new QualityTierPreset
                {
                    tier = GraphicsQualityTier.Medium,
                    displayNameVi = "Trung bình",
                    descriptionVi = "Cân bằng hình ảnh & FPS: MSAA 2x, Render Scale 100%, bóng 70m (2 cascade, 2048px, bóng mềm vừa).",
                    pipelineAsset = urpMedium,
                    defaultRenderScale = 1.0f,
                    msaaSamples = 2,
                    shadowDistance = 70f,
                    shadowCascades = 2,
                    shadowMapResolution = 2048,
                    softShadows = true,
                    enableCharacterOutline = true,
                    defaultVSync = true,
                    lodBias = 1.0f
                },
                new QualityTierPreset
                {
                    tier = GraphicsQualityTier.High,
                    displayNameVi = "Cao",
                    descriptionVi = "Đồ họa sắc nét cho GPU rời: MSAA 4x, Render Scale 100%, bóng 110m (4 cascade, 2048px, bóng mềm cao).",
                    pipelineAsset = urpHigh,
                    defaultRenderScale = 1.0f,
                    msaaSamples = 4,
                    shadowDistance = 110f,
                    shadowCascades = 4,
                    shadowMapResolution = 2048,
                    softShadows = true,
                    enableCharacterOutline = true,
                    defaultVSync = true,
                    lodBias = 1.5f
                }
            };

            EditorUtility.SetDirty(config);
        }

        static void ConfigureQualitySettingsAsset(
            UniversalRenderPipelineAsset urpLow,
            UniversalRenderPipelineAsset urpMedium,
            UniversalRenderPipelineAsset urpHigh)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (assets == null || assets.Length == 0)
                throw new InvalidOperationException("Unable to load ProjectSettings/QualitySettings.asset");

            var qsObj = assets[0];
            var so = new SerializedObject(qsObj);
            var listProp = so.FindProperty("m_QualitySettings");
            if (listProp == null || !listProp.isArray)
                throw new InvalidOperationException("m_QualitySettings property not found.");

            // Keep 3 clean tiers: 0 = Low, 1 = Medium, 2 = High
            listProp.arraySize = 3;

            ConfigureQualitySlot(listProp.GetArrayElementAtIndex(0), "Low", urpLow,
                shadows: 1, shadowRes: 1, shadowCascades: 1, shadowDist: 50f,
                antiAliasing: 0, vSyncCount: 0, lodBias: 0.85f, aniso: 1, skinWeights: 4, mipLimit: 0);

            ConfigureQualitySlot(listProp.GetArrayElementAtIndex(1), "Medium", urpMedium,
                shadows: 2, shadowRes: 2, shadowCascades: 2, shadowDist: 70f,
                antiAliasing: 2, vSyncCount: 1, lodBias: 1.0f, aniso: 2, skinWeights: 4, mipLimit: 0);

            ConfigureQualitySlot(listProp.GetArrayElementAtIndex(2), "High", urpHigh,
                shadows: 2, shadowRes: 2, shadowCascades: 4, shadowDist: 110f,
                antiAliasing: 4, vSyncCount: 1, lodBias: 1.5f, aniso: 2, skinWeights: 4, mipLimit: 0);

            var currentProp = so.FindProperty("m_CurrentQuality");
            if (currentProp != null)
                currentProp.intValue = 0; // Default to Low for smooth Intel UHD startup

            var perPlatform = so.FindProperty("m_PerPlatformDefaultQuality");
            if (perPlatform != null && perPlatform.isArray)
            {
                for (int i = 0; i < perPlatform.arraySize; i++)
                {
                    var elem = perPlatform.GetArrayElementAtIndex(i);
                    var second = elem.FindPropertyRelative("second");
                    if (second != null) second.intValue = 0;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(qsObj);
        }

        static void ConfigureQualitySlot(
            SerializedProperty slot,
            string name,
            RenderPipelineAsset pipeline,
            int shadows,
            int shadowRes,
            int shadowCascades,
            float shadowDist,
            int antiAliasing,
            int vSyncCount,
            float lodBias,
            int aniso,
            int skinWeights,
            int mipLimit)
        {
            SetRelString(slot, "name", name);
            SetRelObj(slot, "customRenderPipeline", pipeline);
            SetRelInt(slot, "shadows", shadows);
            SetRelInt(slot, "shadowResolution", shadowRes);
            SetRelInt(slot, "shadowCascades", shadowCascades);
            SetRelFloat(slot, "shadowDistance", shadowDist);
            SetRelInt(slot, "antiAliasing", antiAliasing);
            SetRelInt(slot, "vSyncCount", vSyncCount);
            SetRelFloat(slot, "lodBias", lodBias);
            SetRelInt(slot, "anisotropicTextures", aniso);
            SetRelInt(slot, "skinWeights", skinWeights);
            SetRelInt(slot, "globalTextureMipmapLimit", mipLimit);
            SetRelInt(slot, "softParticles", 0);
            SetRelInt(slot, "realtimeReflectionProbes", 0);
            SetRelInt(slot, "enableLODCrossFade", name == "Low" ? 0 : 1);
        }

        static void OptimizeStreetMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(StreetMaterialPath);
            var streetShader = Shader.Find("Leaf/StreetLit");
            if (mat == null)
                throw new InvalidOperationException($"Material not found: {StreetMaterialPath}");
            if (streetShader == null)
                throw new InvalidOperationException("Shader 'Leaf/StreetLit' not found or failed to compile.");

            mat.shader = streetShader;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Shade", new Color(0.719f, 0.651f, 0.784f, 1f));
            mat.SetColor("_AerialColor", new Color(0.555f, 0.702f, 0.806f, 1f));
            mat.SetFloat("_AerialStart", 4.0f);
            mat.SetFloat("_AerialRate", 0.017f);
            mat.SetFloat("_AerialMax", 0.74f);
            // Keep Forward pass back-face culled only if watertight; start with Cull Off for banners/thin signs on Forward while strictly 1-sided Back cull on ShadowCaster!
            mat.SetFloat("_Cull", 0f);
            mat.SetFloat("_ShadowCull", 2f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            Debug.Log("[GATE0_OPT] Switched StreetPaint.mat -> Leaf/StreetLit (Contour pass removed, 1-sided ShadowCaster Cull=Back, Instancing=On).");
        }

        static int OptimizeCharacterPrefabShadows()
        {
            var prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Characters" });
            int updatedPrefabs = 0;
            int oneSidedCount = 0;
            int twoSidedKeptCount = 0;

            foreach (var guid in prefabGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;

                var root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;

                bool changed = false;
                try
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        bool needsTwoSided = TwoSidedClothHairKeywords.Any(k =>
                            r.name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);

                        var targetMode = needsTwoSided ? ShadowCastingMode.TwoSided : ShadowCastingMode.On;
                        if (r.shadowCastingMode != targetMode)
                        {
                            r.shadowCastingMode = targetMode;
                            changed = true;
                        }

                        if (targetMode == ShadowCastingMode.TwoSided) twoSidedKeptCount++;
                        else oneSidedCount++;
                    }

                    if (changed)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        updatedPrefabs++;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            Debug.Log($"[GATE0_OPT] Character prefabs shadow audit: updated={updatedPrefabs}, oneSidedRenderers={oneSidedCount}, twoSidedHairClothKept={twoSidedKeptCount}");
            return updatedPrefabs;
        }

        static int OptimizeShowcaseSceneStreetShadows()
        {
            var sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Characters" });
            int updatedScenes = 0;

            foreach (var guid in sceneGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                bool changed = false;

                foreach (var root in scene.GetRootGameObjects())
                {
                    if (!string.Equals(root.name, "KonohaStreet", StringComparison.OrdinalIgnoreCase))
                        continue;

                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        bool noShadow = NonShadowCastingStreetNames.Any(n =>
                            string.Equals(r.name, n, StringComparison.OrdinalIgnoreCase));
                        var targetMode = noShadow ? ShadowCastingMode.Off : ShadowCastingMode.On;
                        if (r.shadowCastingMode != targetMode)
                        {
                            r.shadowCastingMode = targetMode;
                            EditorUtility.SetDirty(r);
                            changed = true;
                        }
                    }
                }

                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    updatedScenes++;
                }
            }

            // Re-open Konoha_Naruto cleanly
            if (File.Exists("Assets/Characters/Naruto/Konoha_Naruto.unity"))
                EditorSceneManager.OpenScene("Assets/Characters/Naruto/Konoha_Naruto.unity", OpenSceneMode.Single);

            Debug.Log($"[GATE0_OPT] Showcase scenes street shadow audit: updatedScenes={updatedScenes}");
            return updatedScenes;
        }

        static void BuildWin64(string outputPath, BuildOptions options)
        {
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var scenes = BenchmarkScenes.Where(File.Exists).ToArray();
            if (scenes.Length == 0)
                throw new InvalidOperationException("No valid benchmark scenes found.");

            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = options
            };

            Debug.Log($"[GATE0_BUILD] Building {outputPath} (options={options}, scenes={scenes.Length})...");
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Build failed for {outputPath}: {report.summary.result}, errors={report.summary.totalErrors}");
            }

            Debug.Log($"[GATE0_BUILD] Succeeded: {outputPath} ({report.summary.totalSize / (1024f * 1024f):F1} MB in {report.summary.totalTime.TotalSeconds:F1}s, warnings={report.summary.totalWarnings})");
        }

        static void SetIntProp(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = value;
        }

        static void SetFloatProp(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
        }

        static void SetRelInt(SerializedProperty parent, string name, int value)
        {
            var p = parent.FindPropertyRelative(name);
            if (p != null) p.intValue = value;
        }

        static void SetRelFloat(SerializedProperty parent, string name, float value)
        {
            var p = parent.FindPropertyRelative(name);
            if (p != null) p.floatValue = value;
        }

        static void SetRelString(SerializedProperty parent, string name, string value)
        {
            var p = parent.FindPropertyRelative(name);
            if (p != null) p.stringValue = value;
        }

        static void SetRelObj(SerializedProperty parent, string name, UnityEngine.Object value)
        {
            var p = parent.FindPropertyRelative(name);
            if (p != null) p.objectReferenceValue = value;
        }
    }
}
