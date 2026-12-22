using System;
using System.IO;
using NarutoGame.Audio;
using NarutoGame.Progression;
using NarutoGame.UI;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Gate 6 Full Game Systems Builder:
    ///   - Creates MainMenu.unity (Scene 0) with live Naruto + Konoha Street backdrop, MainMenuController, AudioListener & GameAudioManager
    ///   - Wires PlayerProgressionAndEconomy, GameAudioManager & GameHUDAndMenusUI into OpenWorld_Shinobi.unity (Scene 1)
    ///   - Configures EditorBuildSettings cleanly: [0] MainMenu.unity, [1] OpenWorld_Shinobi.unity
    ///   - Builds Gate 6 standalone Windows64 verification binary
    /// </summary>
    public static class Gate6FullGameBuilder
    {
        public const string MainMenuScenePath = "Assets/Game/Scenes/MainMenu.unity";

        [MenuItem("Tools/Naruto/Gate 6 - Build MainMenu, Wire Full Systems & Build Win64 Verify")]
        public static void BuildAllAndVerifyWin64()
        {
            WireFullSystemsIntoOpenWorld();
            CreateMainMenuScene();
            ConfigurePrimaryBuildScenes();
            BuildGate6VerifyWin64();
        }

        public static void WireFullSystemsIntoOpenWorld()
        {
            Debug.Log("[GATE6] === Wiring Progression, Economy, Audio & Complete HUD/Menus into OpenWorld_Shinobi ===");
            var scene = EditorSceneManager.OpenScene(Gate3OpenWorldBuilder.OpenWorldScenePath, OpenSceneMode.Single);

            Ensure<PlayerProgressionAndEconomy>("PlayerProgressionAndEconomy");
            Ensure<GameAudioManager>("GameAudioManager");
            Ensure<GameHUDAndMenusUI>("GameHUDAndMenusUI");

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void CreateMainMenuScene()
        {
            Debug.Log("[GATE6] === Creating MainMenu.unity (Scene 0) ===");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.86f, 0.72f, 0.62f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.48f, 0.46f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.28f, 0.26f, 1f);

            var sunGo = new GameObject("SunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.88f, 0.72f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(26f, 138f, 0f);
            RenderSettings.sun = sun;

            // Konoha Street scenic backdrop
            var streetFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Shared/KonohaStreet.fbx");
            var streetMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Shared/StreetPaint.mat");
            if (streetFbx != null)
            {
                var st = (GameObject)PrefabUtility.InstantiatePrefab(streetFbx);
                st.name = "KonohaMenuBackdrop";
                foreach (var mr in st.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (streetMat != null) mr.sharedMaterial = streetMat;
                    mr.shadowCastingMode = (mr.name == "Land" || mr.name == "Avenue" || mr.name == "Canal") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
            }

            // Place Hero Naruto & Sasuke on right side of screen framing the Menu cleanly!
            var narutoPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Characters/NarutoHero/NarutoHero.prefab");
            if (narutoPf != null)
            {
                var n = (GameObject)PrefabUtility.InstantiatePrefab(narutoPf);
                n.transform.position = new Vector3(-0.75f, 0.145f, 26.2f);
                n.transform.rotation = Quaternion.Euler(0f, -15f, 0f);
            }

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.84f, 0.64f, 0.52f, 1f);
            cam.fieldOfView = 35f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.transform.position = new Vector3(0.45f, 1.32f, 29.6f);
            camGo.transform.LookAt(new Vector3(-0.15f, 1.05f, 26.0f));

            new GameObject("GameAudioManager").AddComponent<GameAudioManager>();
            new GameObject("MainMenuController").AddComponent<MainMenuController>();

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            AssetDatabase.SaveAssets();
        }

        public static void ConfigurePrimaryBuildScenes()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(Gate3OpenWorldBuilder.OpenWorldScenePath, true),
            };
            AssetDatabase.SaveAssets();
        }

        public static void BuildGate6VerifyWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();

            string outPath = "Builds/Gate6_FullSystemsVerify_Dev/Naruto_Gate6_Verify.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { MainMenuScenePath, Gate3OpenWorldBuilder.OpenWorldScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            Debug.Log($"[GATE6_BUILD] Building {outPath}...");
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"Gate 6 Verify build failed: {rep.summary.result}, errors={rep.summary.totalErrors}");
            Debug.Log($"[GATE6_BUILD] Succeeded: {outPath} ({rep.summary.totalSize / (1024f * 1024f):F1} MB in {rep.summary.totalTime.TotalSeconds:F1}s)");
        }

        static T Ensure<T>(string name) where T : Component
        {
            var e = UnityEngine.Object.FindObjectOfType<T>();
            if (e != null) return e;
            return new GameObject(name).AddComponent<T>();
        }
    }
}
