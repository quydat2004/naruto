using System;
using System.IO;
using System.Linq;
using NarutoGame.Characters;
using NarutoGame.Party;
using NarutoGame.World;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Gate 3 Open World Builder:
    ///   - Creates serialized URP World Materials (NarutoWorld_Opaque, Foliage, Water, WeatherParticle, LandmarkGlow)
    ///   - Creates Assets/Game/Scenes/OpenWorld_Shinobi.unity with WorldChunkStreamer, WeatherAndDayNightManager,
    ///     Team 7 PartyManager at Konoha South Avenue, MainCamera, and AudioListener
    ///   - Builds standalone Win64 Open-World verification executable
    /// </summary>
    public static class Gate3OpenWorldBuilder
    {
        public const string OpenWorldScenePath = "Assets/Game/Scenes/OpenWorld_Shinobi.unity";
        const string MatDir = "Assets/Game/World/Materials";

        [MenuItem("Tools/Naruto/Gate 3 - Build Open World Scene & Win64 Verify")]
        public static void BuildSceneAndVerifyWin64()
        {
            CreateOpenWorldScene();
            BuildGate3VerifyWin64();
        }

        [MenuItem("Tools/Naruto/Gate 3 - Create OpenWorld_Shinobi Scene")]
        public static void CreateOpenWorldScene()
        {
            Debug.Log("[GATE3] === Creating OpenWorld_Shinobi.unity (4000x4000m 13-Village World) ===");
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory("Assets/Game/Scenes");

            // 1. Create serialized world materials so BuildPipeline NEVER strips shaders
            var matOpaque = CreateOrUpdateMat($"{MatDir}/NarutoWorld_Opaque.mat", "Naruto/WorldCel");
            matOpaque.SetColor("_Tint", Color.white);
            matOpaque.SetColor("_ShadowColor", new Color(0.62f, 0.68f, 0.84f, 1f));
            matOpaque.SetFloat("_CelThreshold", 0.08f);
            matOpaque.SetFloat("_CelSmooth", 0.06f);
            matOpaque.SetFloat("_RimIntensity", 0.14f);
            matOpaque.SetFloat("_WindStrength", 0f);
            matOpaque.enableInstancing = true;
            EditorUtility.SetDirty(matOpaque);

            var matFoliage = CreateOrUpdateMat($"{MatDir}/NarutoWorld_Foliage.mat", "Naruto/WorldCel");
            matFoliage.SetColor("_Tint", Color.white);
            matFoliage.SetColor("_ShadowColor", new Color(0.56f, 0.68f, 0.72f, 1f));
            matFoliage.SetFloat("_CelThreshold", 0.05f);
            matFoliage.SetFloat("_CelSmooth", 0.08f);
            matFoliage.SetFloat("_RimIntensity", 0.18f);
            matFoliage.SetFloat("_WindStrength", 0.14f);
            matFoliage.enableInstancing = true;
            EditorUtility.SetDirty(matFoliage);

            var matWater = CreateOrUpdateMat($"{MatDir}/NarutoWorld_Water.mat", "Naruto/WaterStylized");
            matWater.SetColor("_ShallowColor", new Color(0.20f, 0.72f, 0.86f, 0.88f));
            matWater.SetColor("_DeepColor", new Color(0.08f, 0.34f, 0.58f, 0.94f));
            matWater.SetColor("_FoamColor", new Color(0.92f, 0.98f, 1.0f, 1.0f));
            EditorUtility.SetDirty(matWater);

            var matParticle = CreateOrUpdateMat($"{MatDir}/NarutoWorld_WeatherParticle.mat", "Universal Render Pipeline/Particles/Unlit");
            matParticle.SetColor("_BaseColor", Color.white);
            matParticle.SetFloat("_Surface", 1f); // Transparent
            matParticle.SetFloat("_Blend", 0f);   // Alpha
            matParticle.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            matParticle.renderQueue = 3000;
            EditorUtility.SetDirty(matParticle);

            var matBeacon = CreateOrUpdateMat($"{MatDir}/NarutoWorld_LandmarkGlow.mat", "Naruto/ChakraVFX");
            matBeacon.SetColor("_CoreColor", new Color(1.0f, 0.86f, 0.42f, 1.0f));
            matBeacon.SetColor("_RimColor", new Color(0.96f, 0.36f, 0.14f, 1.0f));
            matBeacon.SetFloat("_SwirlFreq", 8f);
            matBeacon.SetFloat("_SwirlSpeed", 4f);
            matBeacon.SetFloat("_Alpha", 0.85f);
            EditorUtility.SetDirty(matBeacon);

            // 2. Build Open World Scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Main Sun Light
            var sunGo = new GameObject("SunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.89f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sunGo.transform.rotation = Quaternion.Euler(44f, 145f, 0f);
            RenderSettings.sun = sun;

            // Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.56f, 0.78f, 0.96f, 1f);
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 1400f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.transform.position = new Vector3(0f, 6.5f, -158f);
            camGo.transform.LookAt(new Vector3(0f, 3f, -110f));

            // Team 7 Party spawned at Konoha South Avenue (0, 2.0, -145) facing North (+Z) toward Konoha!
            var partyGo = new GameObject("Team7PartyManager");
            var party = partyGo.AddComponent<PartyManager>();
            var specs = new (string key, string disp, Vector3 offset, float hp, float chakra, float atk, float def, bool healer)[]
            {
                ("Naruto",  "Uzumaki Naruto", new Vector3( 0.0f, 0f,  0.0f), 1200f, 300f, 125f, 65f, false),
                ("Sasuke",  "Uchiha Sasuke",  new Vector3(-1.8f, 0f, -1.8f), 1100f, 260f, 140f, 58f, false),
                ("Sakura",  "Haruno Sakura",  new Vector3( 1.8f, 0f, -1.8f), 1150f, 280f, 118f, 72f, true),
                ("Kakashi", "Hatake Kakashi", new Vector3( 0.0f, 0f, -2.8f), 1250f, 250f, 138f, 70f, false),
            };
            Vector3 spawnOrigin = new Vector3(0f, 2.0f, -145f);
            Transform leaderTf = null;

            foreach (var s in specs)
            {
                string pfPath = $"Assets/Game/Characters/{s.key}Hero/{s.key}Hero.prefab";
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(pfPath);
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.name = $"{s.key}Hero";
                inst.transform.position = spawnOrigin + s.offset;
                inst.transform.rotation = Quaternion.identity; // Facing +Z North!
                if (leaderTf == null) leaderTf = inst.transform;

                party.members.Add(new PartyMemberState
                {
                    characterId = s.key,
                    displayName = s.disp,
                    actorObject = inst,
                    heroController = inst.GetComponent<NarutoHeroController>(),
                    signatureVfx = inst.GetComponent<HeroSignatureVFX>(),
                    companionAi = inst.GetComponent<PartyMemberAI>(),
                    maxHp = s.hp,
                    currentHp = s.hp,
                    maxChakra = s.chakra,
                    currentChakra = s.chakra,
                    maxStamina = 100f,
                    currentStamina = 100f,
                    attackPower = s.atk,
                    defense = s.def,
                    isHealer = s.healer
                });
            }

            // WorldChunkStreamer
            var worldGo = new GameObject("WorldChunkStreamer");
            var streamer = worldGo.AddComponent<WorldChunkStreamer>();
            streamer.worldOpaqueMaterial  = matOpaque;
            streamer.worldFoliageMaterial = matFoliage;
            streamer.worldWaterMaterial   = matWater;
            streamer.landmarkGlowMaterial = matBeacon;
            streamer.focusTarget = leaderTf != null ? leaderTf : camGo.transform;

            // Weather & Day/Night Manager
            var weatherGo = new GameObject("WeatherAndDayNightManager");
            var weather = weatherGo.AddComponent<WeatherAndDayNightManager>();
            weather.sunLight = sun;
            weather.mainCamera = cam;
            weather.weatherParticleMaterial = matParticle;
            weather.timeOfDayHours = 14.5f;

            EditorSceneManager.SaveScene(scene, OpenWorldScenePath);
            var buildScenes = EditorBuildSettings.scenes.ToList();
            if (!buildScenes.Any(s => s.path == OpenWorldScenePath))
            {
                buildScenes.Add(new EditorBuildSettingsScene(OpenWorldScenePath, true));
                EditorBuildSettings.scenes = buildScenes.ToArray();
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[GATE3] Created {OpenWorldScenePath} cleanly!");
        }

        public static void BuildGate3VerifyWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();

            string outPath = "Builds/Gate3_OpenWorldVerify_Dev/Naruto_Gate3_Verify.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { OpenWorldScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            Debug.Log($"[GATE3_BUILD] Building {outPath}...");
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"Gate 3 Verify build failed: {rep.summary.result}, errors={rep.summary.totalErrors}");
            Debug.Log($"[GATE3_BUILD] Succeeded: {outPath} ({rep.summary.totalSize / (1024f * 1024f):F1} MB in {rep.summary.totalTime.TotalSeconds:F1}s, warnings={rep.summary.totalWarnings})");
        }

        static Material CreateOrUpdateMat(string path, string shaderName)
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
            else mat.shader = shader;
            return mat;
        }
    }
}
