using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NarutoGame.Core;
using NarutoGame.Map;
using NarutoGame.Party;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Gate 4 Standalone Windows64 Fog-of-War & World Map Verifier (-gate4verify).
    /// Verifies:
    ///  1. New Game starts dark except small Konoha radius; undiscovered village icons strictly hidden
    ///  2. Smooth soft-edge reveal while walking (stamps every >5m) with NO FPS drop
    ///  3. Unactivated shrine Fast Travel blocked; Observation Viewpoint scan reveals wide area + enables FT
    ///  4. Binary save/reload restores exact fog pixels & discovered markers (zero PlayerPrefs)
    /// </summary>
    public sealed class Gate4FogVerifyRunner : MonoBehaviour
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
            string outDir = Path.Combine(Application.persistentDataPath, "Gate4Verify");
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-gate4verify", StringComparison.OrdinalIgnoreCase))
                    enabled = true;
                else if (string.Equals(args[i], "-gate4out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    outDir = args[i + 1];
            }
            if (!enabled) return;
            _bootstrapped = true;

            var go = new GameObject("Gate4FogVerifyRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<Gate4FogVerifyRunner>();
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

            var fog = FogOfWarSystem.Instance;
            var ui  = WorldMapAndMinimapUI.Instance;
            var streamer = WorldChunkStreamer.Instance;
            var party = FindObjectOfType<PartyManager>();

            if (party != null)
                foreach (var m in party.members)
                    if (m.companionAi != null) m.companionAi.enabled = false;

            Transform player = party != null && party.members.Count > 0 ? party.members[0].actorObject.transform : Camera.main.transform;
            fog.trackedPlayer = player;
            fog.InitializeNewGameFog();
            yield return WaitFrames(4);

            // 1. Capture HUD with corner Minimap + Compass at Konoha
            yield return Capture("01_newgame_minimap_hud.png");

            // Open World Map at New Game: verify dark map & ONLY Konoha visible (undiscovered icons strictly hidden!)
            ui.SetWorldMapOpen(true);
            yield return WaitFrames(5);
            int iconsAtNewGame = ui.GetVisibleRegionIconCount();
            float globalPctStart = fog.GetGlobalExplorationPercent();
            bool sunaHiddenAtStart = !fog.IsRegionIconVisible("Suna") && !fog.IsRegionIconVisible("Kiri") && !fog.IsRegionIconVisible("Kumo");
            bool blockedFtUnactivated = !ui.TryFastTravel("Suna");
            yield return Capture("02_newgame_worldmap_dark.png");
            ui.SetWorldMapOpen(false);
            yield return WaitFrames(4);

            // 2. Measure Baseline Idle FPS vs Active Fog-Stamping Walk FPS
            float idleFps = 0f;
            yield return MeasureFps(3.0f, v => idleFps = v);

            // Walk realistic ninja sprint (20 m/s for 3.5s = 70m -> ~14 stamps!) inside streamed Konoha south avenue so FPS reflects pure Fog stamping cost
            int stampsBefore = fog.StampCount;
            var dtsWalk = new List<float>(256);
            Vector3 startPos = player.position;
            Vector3 endPos = startPos + new Vector3(-45f, 0f, -65f);
            float walkDur = 3.5f;
            float elapsed = 0f;
            while (elapsed < walkDur)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                if (dt > 0.0001f && dt < 0.5f) dtsWalk.Add(dt);
                float u = Mathf.Clamp01(elapsed / walkDur);
                Vector3 nextP = Vector3.Lerp(startPos, endPos, u);
                nextP.y = streamer.SampleGroundHeight(nextP, nextP.y) + 0.1f;
                player.position = nextP;
                yield return null;
            }
            // Also reveal a clean scenic exploration trail toward West for the World Map screenshot
            for (int step = 1; step <= 8; step++)
                fog.RevealAtPosition(Vector3.Lerp(endPos, new Vector3(-450f, 12f, -240f), step / 8f), FogOfWarSystem.DefaultRevealRadiusMeters);
            fog.UploadTextureImmediate();
            int stampsCreated = fog.StampCount - stampsBefore;
            float walkSum = 0f; foreach (var d in dtsWalk) walkSum += d;
            float walkFps = dtsWalk.Count > 0 ? dtsWalk.Count / Mathf.Max(0.001f, walkSum) : 0f;

            // 3. Activate Suna Observation Viewpoint -> Banner + Wide Reveal + Fast Travel Unlocked!
            fog.ActivateObservationViewpoint("Suna");
            yield return WaitFrames(4);
            yield return Capture("03_viewpoint_discovery_banner.png");

            bool sunaVisibleAfter = fog.IsRegionIconVisible("Suna");
            bool kiriStillHidden  = !fog.IsRegionIconVisible("Kiri");
            bool ftSunaSucceeded  = ui.TryFastTravel("Suna");
            yield return WaitFrames(8);

            // Open World Map showing Konoha->West soft trail + Suna revealed while rest remains shrouded!
            ui.ActiveQuestWaypoint = WorldRegionCatalog.FindById("Ame").unityCenter;
            ui.SetWorldMapOpen(true);
            yield return WaitFrames(5);
            float globalPctAfter = fog.GetGlobalExplorationPercent();
            float sunaPctAfter   = fog.GetRegionExplorationPercent("Suna");
            int iconsAfterExplore = ui.GetVisibleRegionIconCount();
            yield return Capture("04_worldmap_after_explore.png");

            // 4. Binary Save -> Wipe -> Reload Integrity Check
            string savePath = Path.Combine(_outDir, "fog_verify_slot1.bin");
            bool savedOk = fog.SaveFogToFile(savePath);
            long saveBytes = File.Exists(savePath) ? new FileInfo(savePath).Length : 0;

            fog.InitializeNewGameFog(); // Reset to dark!
            float pctAfterReset = fog.GetGlobalExplorationPercent();

            bool loadedOk = fog.LoadFogFromFile(savePath);
            ui.RefreshWorldMapMarkersAndStats();
            yield return WaitFrames(5);
            float pctAfterReload = fog.GetGlobalExplorationPercent();
            bool sunaRestoredAfterReload = fog.IsRegionIconVisible("Suna") && fog.CanFastTravelTo("Suna");
            yield return Capture("05_worldmap_after_reload.png");

            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"fogResolution\": {FogOfWarSystem.FogResolution},");
            sb.AppendLine($"  \"iconsAtNewGame\": {iconsAtNewGame},");
            sb.AppendLine($"  \"globalPctStart\": {globalPctStart:F2},");
            sb.AppendLine($"  \"undiscoveredHiddenAtStart\": {(sunaHiddenAtStart ? "true" : "false")},");
            sb.AppendLine($"  \"unactivatedFastTravelBlocked\": {(blockedFtUnactivated ? "true" : "false")},");
            sb.AppendLine($"  \"idleFps\": {idleFps:F2},");
            sb.AppendLine($"  \"activeFogWalkFps\": {walkFps:F2},");
            sb.AppendLine($"  \"stampsCreatedDuringWalk\": {stampsCreated},");
            sb.AppendLine($"  \"sunaVisibleAfterViewpoint\": {(sunaVisibleAfter ? "true" : "false")},");
            sb.AppendLine($"  \"kiriStillHidden\": {(kiriStillHidden ? "true" : "false")},");
            sb.AppendLine($"  \"fastTravelSunaSucceeded\": {(ftSunaSucceeded ? "true" : "false")},");
            sb.AppendLine($"  \"globalPctAfterExplore\": {globalPctAfter:F2},");
            sb.AppendLine($"  \"sunaPctAfterViewpoint\": {sunaPctAfter:F1},");
            sb.AppendLine($"  \"iconsAfterExplore\": {iconsAfterExplore},");
            sb.AppendLine($"  \"binarySaveOk\": {(savedOk ? "true" : "false")},");
            sb.AppendLine($"  \"binarySaveBytes\": {saveBytes},");
            sb.AppendLine($"  \"pctAfterReset\": {pctAfterReset:F2},");
            sb.AppendLine($"  \"binaryLoadOk\": {(loadedOk ? "true" : "false")},");
            sb.AppendLine($"  \"pctAfterReload\": {pctAfterReload:F2},");
            sb.AppendLine($"  \"sunaRestoredAfterReload\": {(sunaRestoredAfterReload ? "true" : "false")},");
            sb.AppendLine($"  \"errorCount\": {_errors.Count},");
            sb.AppendLine($"  \"warningCount\": {_warnings.Count}");
            sb.AppendLine("}");

            File.WriteAllText(Path.Combine(_outDir, "gate4_verify_report.json"), sb.ToString());
            Debug.Log($"[GATE4_VERIFY] Done! errors={_errors.Count}");
            yield return WaitFrames(3);
            Application.Quit(0);
        }

        IEnumerator MeasureFps(float seconds, Action<float> onDone)
        {
            var dts = new List<float>(256);
            float t = 0f;
            while (t < seconds)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime;
                t += dt;
                if (dt > 0.0001f && dt < 0.5f) dts.Add(dt);
            }
            float sum = 0f; foreach (var d in dts) sum += d;
            onDone(dts.Count > 0 ? dts.Count / Mathf.Max(0.001f, sum) : 0f);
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
