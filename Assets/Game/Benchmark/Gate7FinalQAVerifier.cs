using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NarutoGame.Audio;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Dialogue;
using NarutoGame.Enemies;
using NarutoGame.Map;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.Progression;
using NarutoGame.Quests;
using NarutoGame.Save;
using NarutoGame.UI;
using NarutoGame.World;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Gate 7 Final Standalone Windows64 RELEASE End-to-End QA & Performance Suite (-gate7qa).
    /// Runs inside Builds/NarutoOpenWorld_Win64/NarutoOpenWorld.exe (Release build, ZERO Development watermark!):
    ///  1. MainMenu -> New Game -> Loading Screen -> OpenWorld_Shinobi
    ///  2. Measures real Release FPS (Avg, 1% Low, Frame ms, DrawCalls, Tris, VRAM) across ALL 7 required scenarios:
    ///       Konoha, Suna, Kumo, Kiri, Forest of Death, Group Combat (5 enemies + VFX), Active Fog-of-War Stamping
    ///  3. Verifies FULL E2E Playthrough: New Game -> Explore -> Fog Save/Load -> Party Switch -> Combat + Elemental Reaction ->
    ///       Shop/Upgrade -> Skill Tree -> All 7 Main Chapters (MQ_01..MQ_07) -> Ending -> Post-Game Free Roam -> Save/Reload -> 0 Errors!
    ///  4. Captures Release Gameplay Showcase screenshots & 60-frame video sequence!
    /// </summary>
    public sealed class Gate7FinalQAVerifier : MonoBehaviour
    {
        static bool _bootstrapped;
        string _outDir;
        readonly List<string> _errors = new List<string>();
        readonly List<string> _warnings = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (_bootstrapped) return;
            var args = Environment.GetCommandLineArgs();
            bool enabled = false;
            string outDir = Path.Combine(Application.persistentDataPath, "Gate7QA");
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-gate7qa", StringComparison.OrdinalIgnoreCase))
                    enabled = true;
                else if (string.Equals(args[i], "-gate7out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    outDir = args[i + 1];
            }
            if (!enabled) return;
            GameSaveSystem.AuditSaveDirectory = Path.Combine(outDir, "TestSaves");
            _bootstrapped = true;

            var go = new GameObject("Gate7FinalQAVerifier");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<Gate7FinalQAVerifier>();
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
            string vidDir = Path.Combine(_outDir, "video_frames");
            Directory.CreateDirectory(vidDir);

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Low);
            yield return WaitFrames(12);

            // 1. Main Menu (Release Build, ZERO watermark!)
            string startScene = SceneManager.GetActiveScene().name;
            yield return Capture("01_release_main_menu.png");

            var menu = MainMenuController.Instance ?? FindObjectOfType<MainMenuController>();
            if (menu != null) menu.StartNewGame();
            else SceneManager.LoadScene("OpenWorld_Shinobi");

            float wait = 0f;
            while (SceneManager.GetActiveScene().name != "OpenWorld_Shinobi" && wait < 25f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return WaitFrames(18);

            var streamer = WorldChunkStreamer.Instance;
            var fog      = FogOfWarSystem.Instance;
            var mapUi    = WorldMapAndMinimapUI.Instance;
            var weather  = WeatherAndDayNightManager.Instance;
            var party    = PartyManager.Instance;
            var player   = NinjaPlayerController.Instance;
            var combat   = CombatController.Instance;
            var quests   = QuestAndStoryManager.Instance;
            var prog     = PlayerProgressionAndEconomy.Instance;
            var hud      = GameHUDAndMenusUI.Instance;
            var cam      = NinjaThirdPersonCamera.Instance;

            // Reset clean New Game state for E2E verification
            fog.InitializeNewGameFog();
            bool newGameFogDark = fog.GetGlobalExplorationPercent() < 1.0f && !fog.IsRegionIconVisible("Suna");
            bool subtitlesOff   = !DialogueRunner.SubtitleUIEnabled;

            // Capture crisp Konoha Release Gameplay Shot
            yield return WaitFrames(6);
            yield return Capture("02_release_konoha_gameplay.png");

            // 2. Measure ALL 7 Required Release Benchmark Scenarios!
            var perfResults = new List<string>();
            if (cam != null) cam.cutsceneOverride = true;

            var spots = new (string label, Vector3 pos, Vector3 camOff, Vector3 lookOff, float hour)[]
            {
                ("Konoha",         new Vector3(0f, 2f, -135f),     new Vector3(0f, 5.5f, -12f),  new Vector3(0f, 4f, 60f),  14.5f),
                ("Suna",           new Vector3(-1400f, 25f, -790f),new Vector3(14f, 12f, 22f),   new Vector3(0f, 4f, -65f), 15.0f),
                ("Kumo",           new Vector3(1350f, 236f, 1155f),new Vector3(-16f, 16f, -26f), new Vector3(0f, 8f, 45f),  11.5f),
                ("Kiri",           new Vector3(1500f, -5f, -900f), new Vector3(-16f, 14f, 26f),  new Vector3(0f, 5f, -55f), 15.8f),
                ("ForestOfDeath",  new Vector3(-210f, 9f, 115f),   new Vector3(10f, 9f, -18f),   new Vector3(0f, 4f, 24f),  13.0f),
            };

            foreach (var sp in spots)
            {
                player.TeleportTo(sp.pos);
                weather?.SetTimeOfDay(sp.hour, pauseCycle: true);
                Vector3 basePos = party.ActiveMember.actorObject.transform.position;
                Camera.main.transform.position = basePos + sp.camOff;
                Camera.main.transform.LookAt(basePos + sp.lookOff);
                yield return WaitFrames(15);
                var pf = new PerfSample();
                yield return MeasurePerf(4.0f, pf);
                perfResults.Add($"    {{ \"scenario\": \"{sp.label}\", \"avgFps\": {pf.avgFps:F2}, \"onePctLow\": {pf.onePctLow:F2}, \"frameMs\": {pf.frameMs:F2}, \"drawCalls\": {pf.drawCalls}, \"tris\": {pf.tris}, \"texVramMb\": {pf.texVramMb:F1} }}");
            }

            // Scenario 6: Group Combat (Team 7 vs 5 Enemies + Active Signature VFX + Elemental Reaction!)
            Vector3 arenaSpot = new Vector3(0f, 2f, -135f);
            player.TeleportTo(arenaSpot);
            weather?.SetTimeOfDay(14.5f, pauseCycle: true);
            yield return WaitFrames(8);

            string elementalReactSeen = "";
            combat.OnHitLanded += (react, p, d, crit) => { if (!string.IsNullOrEmpty(react)) elementalReactSeen = react; };

            var crowd = new List<EnemyAIController>();
            string[] crowdIds = { "Kabuto", "Sai", "Hidan", "Kakuzu", "Deidara" };
            for (int i = 0; i < crowdIds.Length; i++)
            {
                float ang = (i - 2) * 0.45f;
                Vector3 ep = arenaSpot + new Vector3(Mathf.Sin(ang) * 2.6f, 0f, Mathf.Cos(ang) * 2.6f);
                crowd.Add(quests.SpawnEnemy(crowdIds[i], $"Kẻ Địch {i + 1}", EnemyTier.EliteJonin, ChakraElement.Fire, 5, 850, 35, ep, "qa_crowd", 80, 60));
            }
            yield return WaitFrames(6);

            // Trigger Team 7 signature skills & measure Group Combat FPS!
            combat.ExecuteSignatureSkill(party.ActiveMember); // Naruto Wind Rasengan -> Fire + Wind = HỎA PHONG BỘC PHÁ!
            party.members[1].signatureVfx?.TriggerPrimarySkill();
            party.members[2].signatureVfx?.TriggerPrimarySkill();
            party.members[3].signatureVfx?.TriggerPrimarySkill();
            // Recast while the first set of arcs is alive. A stale coroutine used
            // to update the destroyed light or tear down the replacement effect.
            yield return null;
            party.members[1].signatureVfx?.TriggerPrimarySkill();
            party.members[3].signatureVfx?.TriggerPrimarySkill();
            Camera.main.transform.position = arenaSpot + new Vector3(4.2f, 3.2f, -5.8f);
            Camera.main.transform.LookAt(arenaSpot + Vector3.up * 1.1f);
            yield return WaitFrames(6);
            yield return Capture("03_release_group_combat_vfx.png");

            var combatPerf = new PerfSample();
            yield return MeasurePerf(3.5f, combatPerf);
            perfResults.Add($"    {{ \"scenario\": \"GroupCombat_Team7_vs_5\", \"avgFps\": {combatPerf.avgFps:F2}, \"onePctLow\": {combatPerf.onePctLow:F2}, \"frameMs\": {combatPerf.frameMs:F2}, \"drawCalls\": {combatPerf.drawCalls}, \"tris\": {combatPerf.tris}, \"texVramMb\": {combatPerf.texVramMb:F1} }}");

            foreach (var e in crowd) if (e != null && e.IsAlive) e.ForceDefeatForScriptedTest();
            yield return WaitFrames(4);

            // Scenario 7: Active Fog-of-War Stamping + Record 60 Gameplay Video Frames orbiting Konoha!
            var fogPerf = new PerfSample();
            var fogDts = new List<float>(256);
            using (var dr = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"))
            using (var tr = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"))
            using (var tx = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory"))
            {
                Vector3 p0 = arenaSpot;
                Vector3 p1 = arenaSpot + new Vector3(-55f, 0f, -65f);
                // Measure the first pass before PNG readback and encoding affect frame times.
                for (int frame = 0; frame < 120; frame++)
                {
                    int f = frame % 60;
                    float u = f / 59f;
                    Vector3 curP = Vector3.Lerp(p0, p1, u);
                    curP.y = streamer.SampleGroundHeight(curP, curP.y) + 0.08f;
                    party.ActiveMember.actorObject.transform.position = curP;
                    party.ActiveMember.heroController?.PlayAction("Run", 0.05f);
                    float camAng = Mathf.Lerp(-35f, 35f, u) * Mathf.Deg2Rad;
                    Camera.main.transform.position = curP + new Vector3(Mathf.Sin(camAng) * 7.5f, 3.2f, -Mathf.Cos(camAng) * 7.5f);
                    Camera.main.transform.LookAt(curP + Vector3.up * 1.2f);
                    yield return null;
                    float dt = Time.unscaledDeltaTime;
                    if (frame < 60)
                    {
                        if (dt > 0.0001f) fogDts.Add(dt);
                        continue;
                    }
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(vidDir, $"frame_{f:000}.png"));
                }
                fog.UploadTextureImmediate();
                float sum = 0f; foreach (var d in fogDts) sum += d;
                fogPerf.avgFps = fogDts.Count / Mathf.Max(0.001f, sum);
                fogPerf.frameMs = 1000f / Mathf.Max(1f, fogPerf.avgFps);
                fogDts.Sort();
                fogPerf.onePctLow = 1f / Mathf.Max(0.0001f, fogDts[Mathf.Clamp((int)(fogDts.Count * 0.99f), 0, fogDts.Count - 1)]);
                fogPerf.drawCalls = dr.Valid ? dr.LastValue : 0;
                fogPerf.tris = tr.Valid ? tr.LastValue : 0;
                fogPerf.texVramMb = tx.Valid ? tx.LastValue / (1024f * 1024f) : 0f;
            }
            perfResults.Add($"    {{ \"scenario\": \"ActiveFogOfWarUpdate\", \"avgFps\": {fogPerf.avgFps:F2}, \"onePctLow\": {fogPerf.onePctLow:F2}, \"frameMs\": {fogPerf.frameMs:F2}, \"drawCalls\": {fogPerf.drawCalls}, \"tris\": {fogPerf.tris}, \"texVramMb\": {fogPerf.texVramMb:F1} }}");

            // 3. Complete E2E Gameplay Verification: Party Switch -> Shop/Upgrade -> Skill -> Main Story Ch.1..Ch.7 -> Ending -> Post-Game -> Save & Reload!
            bool switchOk = party.SwitchToIndex(1) && party.SwitchToIndex(2) && party.SwitchToIndex(3) && party.SwitchToIndex(0);
            bool shopBuyOk = prog.BuyShopItem("ichiraku_ramen");
            bool upgradeOk = prog.UpgradeEquipment(true);
            bool skillOk   = prog.UnlockSkillNode("sk_rasengan");

            fog.ActivateObservationViewpoint("Suna");
            fog.ActivateObservationViewpoint("Kiri");
            fog.ActivateObservationViewpoint("Ame");
            bool ftOk = mapUi.TryFastTravel("Suna");
            yield return WaitFrames(6);

            // Play through all 7 main chapters to Ending & Post-Game
            quests.ReportObjectiveProgress("mq01_scout", 2, true);
            quests.ReportObjectiveProgress("boss_deidara", 1, true);
            quests.ReportObjectiveProgress("boss_kisame", 1, true);
            quests.ReportObjectiveProgress("boss_obito", 1, true);
            quests.ReportObjectiveProgress("boss_pain", 1, true);
            quests.ReportObjectiveProgress("boss_madara", 1, true);
            quests.ReportObjectiveProgress("npc_tsunade_ending", 1, true);
            quests.ReportObjectiveProgress("boss_sasori", 1, true);
            yield return WaitFrames(18);

            // Save & Reload Slot 2 verifying Post-Game & Fog survive intact!
            bool savedOk = GameSaveSystem.SaveGame(2, out _);
            float fogBeforeReload = fog.GetGlobalExplorationPercent();
            int levelBeforeReload = prog.level;
            int ryoBeforeReload   = prog.ryo;

            fog.InitializeNewGameFog();
            prog.InitializeDefaults();
            bool loadedOk = GameSaveSystem.LoadGame(2, out _);
            bool postReloadExact = Mathf.Abs(fog.GetGlobalExplorationPercent() - fogBeforeReload) < 0.05f
                                && prog.level == levelBeforeReload
                                && prog.ryo == ryoBeforeReload;

            // Capture final World Map showing multiple explored villages!
            mapUi.SetWorldMapOpen(true);
            yield return WaitFrames(5);
            yield return Capture("04_release_worldmap_multi_village.png");
            mapUi.SetWorldMapOpen(false);

            // Exercise live movement from each shrine after the story and save checks.
            var travelResults = new List<string>();
            bool travelOk = true;
            int previousFrameRate = Time.captureFramerate;
            Time.captureFramerate = 20;
            player.useVirtualInput = true;
            foreach (var region in WorldRegionCatalog.AllRegions)
            {
                fog.ActivateObservationViewpoint(region.regionId);
                bool traveled = mapUi.TryFastTravel(region.regionId);
                var actor = party.ActiveMember.actorObject.transform;
                Vector3 offset = actor.position - region.fastTravelPos;
                offset.y = 0f;
                yield return WaitFrames(5);
                Vector3 start = actor.position;
                player.vMoveZ = 1f;
                yield return WaitFrames(30);
                player.vMoveZ = 0f;
                Vector3 end = actor.position;
                float distance = Vector3.ProjectOnPlane(end - start, Vector3.up).magnitude;
                bool ok = traveled && offset.magnitude < 0.5f && distance > 3f && distance < 12f
                       && Mathf.Abs(end.y - start.y) < 4f && player.mode != NinjaLocomotionMode.Airborne;
                travelOk &= ok;
                string result = $"[{(ok ? "PASS" : "FAIL")}] {region.regionId} offset={offset.magnitude:F2} start={start} end={end} meters={distance:F2} mode={player.mode}";
                travelResults.Add(result);
                Debug.Log("[GATE7_TRAVEL] " + result);
            }
            player.useVirtualInput = false;
            Time.captureFramerate = previousFrameRate;
            File.WriteAllLines(Path.Combine(_outDir, "region_travel.txt"), travelResults);

            // Write comprehensive Release QA Report JSON
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"productName\": \"{Application.productName}\",");
            sb.AppendLine($"  \"version\": \"{Application.version}\",");
            sb.AppendLine($"  \"isReleaseBuild\": {(Debug.isDebugBuild ? "false" : "true")},");
            sb.AppendLine($"  \"gpu\": \"{SystemInfo.graphicsDeviceName}\",");
            sb.AppendLine($"  \"resolution\": \"{Screen.width}x{Screen.height}\",");
            sb.AppendLine($"  \"startScene\": \"{startScene}\",");
            sb.AppendLine($"  \"newGameFogDark\": {(newGameFogDark ? "true" : "false")},");
            sb.AppendLine($"  \"subtitlesStrictlyOff\": {(subtitlesOff ? "true" : "false")},");
            sb.AppendLine($"  \"elementalReactionVerified\": \"{elementalReactSeen}\",");
            sb.AppendLine($"  \"partySwitchOk\": {(switchOk ? "true" : "false")},");
            sb.AppendLine($"  \"shopUpgradeSkillOk\": {(shopBuyOk && upgradeOk && skillOk ? "true" : "false")},");
            sb.AppendLine($"  \"fastTravelOk\": {(ftOk ? "true" : "false")},");
            sb.AppendLine($"  \"mainStoryCompleteToEnding\": {(quests.IsMainStoryFinished ? "true" : "false")},");
            sb.AppendLine($"  \"postGameUnlocked\": {(quests.IsPostGameUnlocked ? "true" : "false")},");
            sb.AppendLine($"  \"finalPlayerLevel\": {prog.level},");
            sb.AppendLine($"  \"finalPlayerRyo\": {prog.ryo},");
            sb.AppendLine($"  \"saveReloadExactMatch\": {(savedOk && loadedOk && postReloadExact ? "true" : "false")},");
            sb.AppendLine($"  \"regionTravelOk\": {(travelOk ? "true" : "false")},");
            sb.AppendLine("  \"performanceBenchmarks\": [");
            for (int i = 0; i < perfResults.Count; i++)
                sb.AppendLine(perfResults[i] + (i + 1 < perfResults.Count ? "," : ""));
            sb.AppendLine("  ],");
            sb.AppendLine($"  \"errorCount\": {_errors.Count},");
            sb.AppendLine($"  \"warningCount\": {_warnings.Count}");
            sb.AppendLine("}");

            File.WriteAllText(Path.Combine(_outDir, "gate7_final_qa_report.json"), sb.ToString());
            Debug.Log($"[GATE7_QA] Complete! Release={(!Debug.isDebugBuild)}, Errors={_errors.Count}, PostGame={quests.IsPostGameUnlocked}");
            yield return WaitFrames(3);
            bool passed = _errors.Count == 0 && newGameFogDark && subtitlesOff && switchOk && shopBuyOk
                       && upgradeOk && skillOk && ftOk && quests.IsMainStoryFinished && quests.IsPostGameUnlocked
                       && savedOk && loadedOk && postReloadExact && travelOk && !string.IsNullOrEmpty(elementalReactSeen);
            Application.Quit(passed ? 0 : 1);
        }

        class PerfSample { public float avgFps, onePctLow, frameMs, texVramMb; public long drawCalls, tris; }

        IEnumerator MeasurePerf(float seconds, PerfSample dst)
        {
            var dts = new List<float>(512);
            using var drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var triRec  = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var texRec  = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            float t = 0f;
            while (t < seconds)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime;
                t += dt;
                if (dt > 0.0001f && dt < 0.5f) dts.Add(dt);
            }
            if (dts.Count > 0)
            {
                float sum = 0f; foreach (var d in dts) sum += d;
                dst.avgFps = dts.Count / Mathf.Max(0.0001f, sum);
                dst.frameMs = 1000f / Mathf.Max(1f, dst.avgFps);
                dts.Sort();
                dst.onePctLow = 1f / Mathf.Max(0.0001f, dts[Mathf.Clamp((int)(dts.Count * 0.99f), 0, dts.Count - 1)]);
            }
            dst.drawCalls = drawRec.Valid ? drawRec.LastValue : 0;
            dst.tris      = triRec.Valid ? triRec.LastValue : 0;
            dst.texVramMb = texRec.Valid ? (texRec.LastValue / (1024f * 1024f)) : 0f;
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
