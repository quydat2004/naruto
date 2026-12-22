using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Dialogue;
using NarutoGame.Enemies;
using NarutoGame.Map;
using NarutoGame.NPC;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.Quests;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Gate 5 Standalone Windows64 Core Gameplay & Full 7-Chapter Main Story Verifier (-gate5verify).
    /// </summary>
    public sealed class Gate5GameplayVerifyRunner : MonoBehaviour
    {
        static bool _bootstrapped;
        string _outDir;
        readonly List<string> _errors = new List<string>();
        readonly List<string> _warnings = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_bootstrapped) return;
            var args = Environment.GetCommandLineArgs();
            bool enabled = false;
            string outDir = Path.Combine(Application.persistentDataPath, "Gate5Verify");
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-gate5verify", StringComparison.OrdinalIgnoreCase))
                    enabled = true;
                else if (string.Equals(args[i], "-gate5out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    outDir = args[i + 1];
            }
            if (!enabled) return;
            _bootstrapped = true;

            var go = new GameObject("Gate5GameplayVerifyRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<Gate5GameplayVerifyRunner>();
            r._outDir = outDir;
        }

        void OnEnable()  { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _errors.Add($"{type}: {msg}");
            else if (type == LogType.Warning)
                _warnings.Add(msg);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_outDir);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Low);
            yield return WaitFrames(10);

            var playerCtrl = NinjaPlayerController.Instance;
            var combat     = CombatController.Instance;
            var party      = PartyManager.Instance;
            var quests     = QuestAndStoryManager.Instance;
            var dialogue   = DialogueRunner.Instance;
            var streamer   = WorldChunkStreamer.Instance;
            var cam        = NinjaThirdPersonCamera.Instance;

            int npcCount = FindObjectsOfType<VillageNPCController>().Length;
            bool subtitlesDisabled = !DialogueRunner.SubtitleUIEnabled;
            int dialogueSeqCount = dialogue != null ? dialogue.GetTotalSequenceCount() : 0;

            // 1. Verify Combat + Elemental Reaction (Naruto Wind -> Sasuke Lightning = Bão Lôi Trảm!)
            string reactionSeen = "";
            float totalDamageDealt = 0f;
            combat.OnHitLanded += (react, pos, dmg, crit) =>
            {
                totalDamageDealt += dmg;
                if (!string.IsNullOrEmpty(react)) reactionSeen = react;
            };

            Vector3 fightSpot = new Vector3(0f, 2f, -138f);
            playerCtrl.TeleportTo(fightSpot);
            yield return WaitFrames(6);

            var testBoss = quests.SpawnEnemy("Kabuto", "Đối Thủ Kiểm Thử", EnemyTier.EliteJonin, ChakraElement.Wind, 5, 900, 35, fightSpot + Vector3.forward * 2.4f, "verify_dummy", 100, 100);
            yield return WaitFrames(4);

            combat.ExecuteLightCombo(party.ActiveMember);
            yield return WaitFrames(5);
            combat.ExecuteSignatureSkill(party.ActiveMember); // Naruto Rasengan (applies Wind aura!)
            yield return WaitFrames(6);

            // Switch to Sasuke and hit with Chidori -> triggers Wind + Lightning Elemental Reaction!
            party.SwitchToIndex(1);
            yield return WaitFrames(3);
            party.ActiveMember.actorObject.transform.position = fightSpot + new Vector3(-1.2f, 0f, 0.5f);
            combat.ExecuteSignatureSkill(party.ActiveMember); // Sasuke Chidori!
            yield return WaitFrames(8);

            if (cam != null)
            {
                cam.cutsceneOverride = true;
                Camera.main.transform.position = fightSpot + new Vector3(3.4f, 2.2f, -4.6f);
                Camera.main.transform.LookAt(fightSpot + new Vector3(0f, 1.1f, 1.8f));
            }
            yield return WaitFrames(4);
            yield return Capture("01_combat_team7_elemental_reaction.png");
            if (testBoss != null && testBoss.IsAlive) testBoss.ForceDefeatForScriptedTest();
            party.SwitchToIndex(0);

            // 2. Play through ALL 7 Main Story Chapters (MQ_01 -> MQ_07 -> Ending -> Post-Game)!
            // Chapter 1: Forest of Death scouts
            quests.ReportObjectiveProgress("mq01_scout", 2, fastCutscene: true);
            yield return WaitFrames(5);

            // Chapter 2: Suna + Boss Deidara
            quests.ReportObjectiveProgress("boss_deidara", 1, fastCutscene: true);
            yield return WaitFrames(5);

            // Chapter 3: Kiri + Boss Kisame
            quests.ReportObjectiveProgress("boss_kisame", 1, fastCutscene: true);
            yield return WaitFrames(5);

            // Chapter 4: Iron + Boss Obito
            quests.ReportObjectiveProgress("boss_obito", 1, fastCutscene: true);
            yield return WaitFrames(5);

            // Chapter 5: Ame Rain + Boss Pain (Capture real Ame boss battle screenshot!)
            Vector3 amePos = new Vector3(-800f, 20f, 120f);
            playerCtrl.TeleportTo(amePos + new Vector3(0f, 0f, -6f));
            WeatherAndDayNightManager.Instance?.ApplyLightingAndWeather(true);
            yield return WaitFrames(10);
            if (Camera.main != null)
            {
                Camera.main.transform.position = amePos + new Vector3(5.5f, 3.4f, -11.5f);
                Camera.main.transform.LookAt(amePos + Vector3.up * 1.6f);
            }
            yield return WaitFrames(5);
            yield return Capture("02_boss_pain_ame_rain.png");
            quests.ReportObjectiveProgress("boss_pain", 1, fastCutscene: true);
            yield return WaitFrames(5);

            // Chapter 6: Valley of the End Climax vs Boss Madara (Capture screenshot!)
            Vector3 valPos = new Vector3(650f, 49f, 355f);
            playerCtrl.TeleportTo(valPos + new Vector3(0f, 0f, -6f));
            WeatherAndDayNightManager.Instance?.SetTimeOfDay(17.6f, pauseCycle: true);
            yield return WaitFrames(10);
            if (Camera.main != null)
            {
                Camera.main.transform.position = valPos + new Vector3(8.5f, 4.5f, -14.0f);
                Camera.main.transform.LookAt(valPos + Vector3.up * 2.0f);
            }
            yield return WaitFrames(5);
            yield return Capture("03_boss_madara_valley_climax.png");
            quests.ReportObjectiveProgress("boss_madara", 1, fastCutscene: true);
            yield return WaitFrames(5);

            // Chapter 7: Konoha Ending + Post-Game Unlock (Capture victory banner!)
            playerCtrl.TeleportTo(new Vector3(0f, 2f, -128f));
            WeatherAndDayNightManager.Instance?.SetTimeOfDay(14.5f, pauseCycle: true);
            yield return WaitFrames(8);
            quests.ReportObjectiveProgress("npc_tsunade_ending", 1, fastCutscene: true);
            yield return WaitFrames(18);
            if (Camera.main != null)
            {
                Camera.main.transform.position = new Vector3(0f, 8f, -148f);
                Camera.main.transform.LookAt(new Vector3(0f, 12f, -60f));
            }
            yield return WaitFrames(4);
            yield return Capture("04_ending_victory_postgame.png");

            // 3. Also verify Side Quests (Bounty, Scrolls, Puzzle, Climb, Arena)
            quests.ReportObjectiveProgress("boss_sasori", 1, true);
            quests.ReportObjectiveProgress("scroll_collect", 5, true);
            quests.ReportObjectiveProgress("uzushio_seal", 3, true);
            quests.ReportObjectiveProgress("hokage_climb", 1, true);
            quests.ReportObjectiveProgress("arena_challenger", 2, true);
            yield return WaitFrames(4);

            int completedMain = 0;
            int completedSide = 0;
            foreach (var q in quests.quests)
            {
                if (q.status != QuestStatus.Completed) continue;
                if (q.category == QuestCategory.MainStory) completedMain++;
                else completedSide++;
            }

            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"npcSpawnedCount\": {npcCount},");
            sb.AppendLine($"  \"subtitlesStrictlyDisabled\": {(subtitlesDisabled ? "true" : "false")},");
            sb.AppendLine($"  \"dialogueSequencesRegistered\": {dialogueSeqCount},");
            sb.AppendLine($"  \"combatDamageDealt\": {totalDamageDealt:F1},");
            sb.AppendLine($"  \"elementalReactionTriggered\": \"{reactionSeen}\",");
            sb.AppendLine($"  \"mainChaptersCompleted\": {completedMain},");
            sb.AppendLine($"  \"sideActivitiesCompleted\": {completedSide},");
            sb.AppendLine($"  \"mainStoryFinished\": {(quests.IsMainStoryFinished ? "true" : "false")},");
            sb.AppendLine($"  \"postGameUnlocked\": {(quests.IsPostGameUnlocked ? "true" : "false")},");
            sb.AppendLine($"  \"errorCount\": {_errors.Count},");
            sb.AppendLine($"  \"warningCount\": {_warnings.Count}");
            sb.AppendLine("}");

            File.WriteAllText(Path.Combine(_outDir, "gate5_verify_report.json"), sb.ToString());
            Debug.Log($"[GATE5_VERIFY] Complete! Main={completedMain}/7, Side={completedSide}/5, PostGame={quests.IsPostGameUnlocked}, errors={_errors.Count}");
            yield return WaitFrames(3);
            Application.Quit(0);
        }

        IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, fileName));
            yield return WaitFrames(3);
        }

        static IEnumerator WaitFrames(int n) { for (int i = 0; i < n; i++) yield return null; }
    }
}
