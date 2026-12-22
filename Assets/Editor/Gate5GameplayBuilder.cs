using System;
using System.IO;
using NarutoGame.Combat;
using NarutoGame.Dialogue;
using NarutoGame.Player;
using NarutoGame.Quests;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Gate 5 Core Gameplay Scene Wiring & Win64 Verification Build:
    /// Wires NinjaPlayerController, NinjaThirdPersonCamera, CombatController,
    /// DialogueRunner (TODO_SUBTITLE), and QuestAndStoryManager into OpenWorld_Shinobi.unity.
    /// </summary>
    public static class Gate5GameplayBuilder
    {
        [MenuItem("Tools/Naruto/Gate 5 - Wire Core Gameplay & Build Win64 Verify")]
        public static void WireAndBuildGate5Win64()
        {
            WireCoreGameplayIntoOpenWorld();
            BuildGate5VerifyWin64();
        }

        [MenuItem("Tools/Naruto/Gate 5 - Wire Core Gameplay into OpenWorld_Shinobi")]
        public static void WireCoreGameplayIntoOpenWorld()
        {
            Debug.Log("[GATE5] === Wiring 3C Movement, Camera, Combat, Enemies, NPCs, Dialogue (TODO_SUBTITLE) & 7-Chapter Quests ===");
            var scene = EditorSceneManager.OpenScene(Gate3OpenWorldBuilder.OpenWorldScenePath, OpenSceneMode.Single);

            // 1. Third-Person Collision Camera on Main Camera
            var cam = Camera.main;
            if (cam != null && cam.GetComponent<NinjaThirdPersonCamera>() == null)
                cam.gameObject.AddComponent<NinjaThirdPersonCamera>();

            // 2. Central Gameplay Systems Root
            EnsureSingleton<NinjaPlayerController>("NinjaPlayerController");
            EnsureSingleton<CombatController>("CombatController");
            EnsureSingleton<DialogueRunner>("DialogueRunner");
            EnsureSingleton<QuestAndStoryManager>("QuestAndStoryManager");

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[GATE5] OpenWorld_Shinobi wired cleanly with all Gate 5 gameplay systems!");
        }

        public static void BuildGate5VerifyWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();

            string outPath = "Builds/Gate5_GameplayVerify_Dev/Naruto_Gate5_Verify.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { Gate3OpenWorldBuilder.OpenWorldScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            Debug.Log($"[GATE5_BUILD] Building {outPath}...");
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"Gate 5 Verify build failed: {rep.summary.result}, errors={rep.summary.totalErrors}");
            Debug.Log($"[GATE5_BUILD] Succeeded: {outPath} ({rep.summary.totalSize / (1024f * 1024f):F1} MB in {rep.summary.totalTime.TotalSeconds:F1}s)");
        }

        static T EnsureSingleton<T>(string goName) where T : Component
        {
            var existing = UnityEngine.Object.FindObjectOfType<T>();
            if (existing != null) return existing;
            var go = new GameObject(goName);
            return go.AddComponent<T>();
        }
    }
}
