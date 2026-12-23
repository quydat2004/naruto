using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.Quests;
using NarutoGame.World;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Deterministic BEFORE vs AFTER Animation & VFX Capture & Benchmark Harness (-animvfxcompare).
    /// Runs identical scripted sequences at identical camera angles in Konoha Central, Kiri Water,
    /// Ame Rain & Forest of Death, recording:
    ///   - 1.0x full action showcase frames (Idle, Walk/Run/Turn/Stop, Jump/Land, Climb, Water/Swim,
    ///     Combo, Dodge, Rasengan, Chidori, Sakura Impact/Heal, Kakashi Raikiri/Kamui, Shadow Clone, Rain/Leaves)
    ///   - 0.25x true slow-motion inspection frames (Time.timeScale = 0.25f) for frame-by-frame audit
    ///   - Win64 performance benchmarks (FPS, 1% Low, CPU/GPU ms, DrawCalls, Particles, VRAM) across 5 scenes!
    /// </summary>
    public sealed class AnimVFXCompareRunner : MonoBehaviour
    {
        static bool _bootstrapped;
        string _outDir;
        string _phase = "before";
        readonly List<string> _errors = new List<string>();
        readonly List<string> _warnings = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_bootstrapped) return;
            var args = Environment.GetCommandLineArgs();
            bool enabled = false;
            string outDir = Path.Combine(Application.persistentDataPath, "AnimVFXCompare");
            string phase = "before";
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-animvfxcompare", StringComparison.OrdinalIgnoreCase))
                    enabled = true;
                else if (string.Equals(args[i], "-avout", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    outDir = args[i + 1];
                else if (string.Equals(args[i], "-avphase", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    phase = args[i + 1];
            }
            if (!enabled) return;
            _bootstrapped = true;

            var go = new GameObject("AnimVFXCompareRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<AnimVFXCompareRunner>();
            r._outDir = outDir;
            r._phase = phase;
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

        int _vidFrameIdx;
        int _slowFrameIdx;
        string _vidDir;
        string _slowDir;

        IEnumerator Start()
        {
            Directory.CreateDirectory(_outDir);
            _vidDir  = Path.Combine(_outDir, $"{_phase}_1x_frames");
            _slowDir = Path.Combine(_outDir, $"{_phase}_025x_frames");
            Directory.CreateDirectory(_vidDir);
            Directory.CreateDirectory(_slowDir);

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Low);

            // If booted on MainMenu, immediately enter OpenWorld_Shinobi
            if (SceneManager.GetActiveScene().name != "OpenWorld_Shinobi")
            {
                SceneManager.LoadScene("OpenWorld_Shinobi");
                while (SceneManager.GetActiveScene().name != "OpenWorld_Shinobi")
                    yield return null;
            }
            yield return WaitFrames(15);

            var streamer = WorldChunkStreamer.Instance;
            var weather  = WeatherAndDayNightManager.Instance;
            var party    = PartyManager.Instance;
            var player   = NinjaPlayerController.Instance;
            var combat   = CombatController.Instance;
            var quests   = QuestAndStoryManager.Instance;
            var camCtrl  = NinjaThirdPersonCamera.Instance;
            var cam      = Camera.main;

            if (camCtrl != null) camCtrl.cutsceneOverride = true;
            if (player != null) player.inputLocked = true;
            if (party != null)
            {
                party.allowKeyboardSwitch = false;
                foreach (var m in party.members)
                    if (m.companionAi != null) m.companionAi.enabled = false;
            }

            // Stage Center: Central Konoha South Avenue (exact reproducible anchor!)
            Vector3 stageOrigin = new Vector3(0f, 2f, -135f);
            streamer.ForceStreamImmediate(stageOrigin);
            stageOrigin.y = streamer.SampleGroundHeight(stageOrigin, 2f) + 0.04f;
            weather?.SetTimeOfDay(14.8f, pauseCycle: true);

            GameObject narutoGo  = party.members[0].actorObject;
            GameObject sasukeGo  = party.members[1].actorObject;
            GameObject sakuraGo  = party.members[2].actorObject;
            GameObject kakashiGo = party.members[3].actorObject;

            void PlaceActor(GameObject go, Vector3 pos, float yawDeg)
            {
                var cc = go.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
                if (cc != null) cc.enabled = true;
            }

            // Park companions slightly off to side during Naruto solo locomotion reel
            PlaceActor(narutoGo,  stageOrigin, 0f);
            PlaceActor(sasukeGo,  stageOrigin + new Vector3(-6.0f, 0f, 3.0f), 15f);
            PlaceActor(sakuraGo,  stageOrigin + new Vector3( 6.0f, 0f, 3.0f), -15f);
            PlaceActor(kakashiGo, stageOrigin + new Vector3(-8.0f, 0f, 5.0f), 20f);

            // Spawn a sturdy training opponent ahead of Naruto (stationary dummy so Combo & Rasengan hit cleanly!)
            Vector3 enemyPos = stageOrigin + new Vector3(0f, 0f, 2.05f);
            var dummy = quests.SpawnEnemy("Kabuto", "Mộc Nhân Kiểm Thử", EnemyTier.EliteJonin, ChakraElement.Fire, 5, 12000f, 10f, enemyPos, "compare_dummy", 0, 0);
            if (dummy != null) { dummy.attackRange = 0.05f; dummy.moveSpeed = 0f; dummy.detectRange = 0f; }
            yield return WaitFrames(6);

            // =====================================================================
            // PART A: 1.0x SHOWCASE REEL (Same Camera Angles Before & After!)
            // =====================================================================
            Time.timeScale = 1.0f;

            // 1. IDLE (Front 3/4 portrait showing breathing, weight shift, hair/headband breeze, expressions)
            party.members[0].heroController?.PlayAction("Idle", 0.05f);
            SetCam(cam, stageOrigin + new Vector3(1.45f, 1.32f, 2.65f), stageOrigin + new Vector3(0f, 1.05f, 0f));
            yield return RecordReel(14, false, 0.04f);
            yield return CaptureKey($"{_phase}_01_idle.png");

            // 2. WALK -> RUN -> SHARP TURN -> STOP (Side-tracking camera to expose/verify ZERO foot sliding!)
            PlaceActor(narutoGo, stageOrigin + new Vector3(-3.5f, 0f, -2.0f), 90f);
            party.members[0].heroController?.PlayAction("Walk", 0.06f);
            for (int f = 0; f < 16; f++)
            {
                float u = f / 15f;
                Vector3 p = Vector3.Lerp(stageOrigin + new Vector3(-3.5f, 0f, -2.0f), stageOrigin + new Vector3(0.2f, 0f, -2.0f), u);
                p.y = streamer.SampleGroundHeight(p, stageOrigin.y) + 0.03f;
                PlaceActor(narutoGo, p, 90f);
                SetCam(cam, p + new Vector3(0.4f, 1.35f, -3.6f), p + Vector3.up * 0.95f);
                yield return WaitFrames(2);
                yield return CaptureSeq(false);
            }
            // Run + Turn 180 deg + Stop
            party.members[0].heroController?.PlayAction("Run", 0.06f);
            for (int f = 0; f < 18; f++)
            {
                float u = f / 17f;
                float yaw = u < 0.65f ? 90f : Mathf.Lerp(90f, -90f, (u - 0.65f) / 0.35f);
                Vector3 p = u < 0.65f
                    ? Vector3.Lerp(stageOrigin + new Vector3(0.2f, 0f, -2.0f), stageOrigin + new Vector3(5.2f, 0f, -2.0f), u / 0.65f)
                    : Vector3.Lerp(stageOrigin + new Vector3(5.2f, 0f, -2.0f), stageOrigin + new Vector3(3.4f, 0f, -2.0f), (u - 0.65f) / 0.35f);
                p.y = streamer.SampleGroundHeight(p, stageOrigin.y) + 0.03f;
                PlaceActor(narutoGo, p, yaw);
                SetCam(cam, p + new Vector3(0.0f, 1.55f, -4.1f), p + Vector3.up * 0.95f);
                yield return WaitFrames(2);
                yield return CaptureSeq(false);
            }
            party.members[0].heroController?.PlayAction("Idle", 0.08f);
            yield return CaptureKey($"{_phase}_02_run_turn.png");

            // 3. JUMP -> FALL -> LAND
            PlaceActor(narutoGo, stageOrigin, 0f);
            SetCam(cam, stageOrigin + new Vector3(2.8f, 1.65f, 2.2f), stageOrigin + Vector3.up * 1.15f);
            party.members[0].heroController?.PlayAction("Jump", 0.05f);
            for (int f = 0; f < 16; f++)
            {
                float u = f / 15f;
                float h = Mathf.Sin(u * Mathf.PI) * 1.75f;
                if (f == 8) party.members[0].heroController?.PlayAction("Fall", 0.06f);
                if (f == 13) party.members[0].heroController?.PlayAction("Land", 0.05f);
                PlaceActor(narutoGo, stageOrigin + Vector3.up * h, 0f);
                yield return WaitFrames(2);
                yield return CaptureSeq(false);
            }

            // 4. CLIMB & WATER-WALK / SWIM
            party.members[0].heroController?.PlayAction("Climb", 0.05f);
            for (int f = 0; f < 10; f++)
            {
                PlaceActor(narutoGo, stageOrigin + new Vector3(0f, 0.5f + f * 0.16f, 0f), 0f);
                SetCam(cam, stageOrigin + new Vector3(2.4f, 1.8f + f * 0.12f, -2.4f), stageOrigin + new Vector3(0f, 1.4f + f * 0.16f, 0f));
                yield return WaitFrames(2);
                yield return CaptureSeq(false);
            }

            // 5. 3-HIT COMBO + DODGE + RASENGAN + SHADOW CLONE (Naruto vs Dummy)
            PlaceActor(narutoGo, stageOrigin, 0f);
            if (dummy != null) { dummy.transform.position = stageOrigin + new Vector3(0f, 0f, 1.95f); dummy.transform.rotation = Quaternion.Euler(0f, 180f, 0f); }
            SetCam(cam, stageOrigin + new Vector3(2.75f, 1.65f, -1.9f), stageOrigin + new Vector3(0f, 1.05f, 1.2f));

            combat.ExecuteLightCombo(party.members[0]);
            yield return RecordReel(6, false, 0.04f);
            combat.ExecuteLightCombo(party.members[0]);
            yield return RecordReel(6, false, 0.04f);
            combat.ExecuteLightCombo(party.members[0]);
            yield return RecordReel(6, false, 0.04f);
            yield return CaptureKey($"{_phase}_03_combo_impact.png");

            party.members[0].heroController?.PlayAction("Dodge", 0.05f);
            yield return RecordReel(8, false, 0.04f);

            // Reset cooldowns & full chakra for crisp signature skill showcase
            foreach (var m in party.members) { m.currentChakra = m.maxChakra; m.skillCooldown = 0f; m.ultimateCooldown = 0f; }

            // RASENGAN
            combat.ExecuteSignatureSkill(party.members[0]);
            yield return RecordReel(12, false, 0.04f);
            yield return CaptureKey($"{_phase}_04_naruto_rasengan.png");

            // SHADOW CLONE
            combat.ExecuteUltimateJutsu(party, party.members[0]);
            yield return RecordReel(12, false, 0.04f);
            yield return CaptureKey($"{_phase}_05_naruto_shadowclone.png");

            // 6. TEAM 7 SIGNATURES SIDE-BY-SIDE (Sasuke Chidori, Sakura Impact + Heal, Kakashi Raikiri + Kamui)
            PlaceActor(sasukeGo,  stageOrigin + new Vector3(-2.1f, 0f, 0f), 0f);
            PlaceActor(sakuraGo,  stageOrigin + new Vector3( 0.0f, 0f, 0f), 0f);
            PlaceActor(kakashiGo, stageOrigin + new Vector3( 2.1f, 0f, 0f), 0f);
            PlaceActor(narutoGo,  stageOrigin + new Vector3(-4.5f, 0f, -2.5f), 0f);
            SetCam(cam, stageOrigin + new Vector3(0.0f, 2.2f, 5.2f), stageOrigin + new Vector3(0.0f, 1.0f, 0.0f));

            party.members[1].heroController?.PlayAction("Rasengan", 0.05f);
            party.members[1].signatureVfx?.TriggerPrimarySkill(); // Chidori
            party.members[2].heroController?.PlayAction("Combo3", 0.05f);
            party.members[2].signatureVfx?.TriggerPrimarySkill(); // Sakura Impact
            party.members[3].heroController?.PlayAction("Rasengan", 0.05f);
            party.members[3].signatureVfx?.TriggerPrimarySkill(); // Raikiri
            yield return RecordReel(14, false, 0.04f);
            yield return CaptureKey($"{_phase}_06_team7_primary_vfx.png");

            party.members[2].signatureVfx?.TriggerSecondarySkill(); // Sakura Heal
            party.members[3].signatureVfx?.TriggerSecondarySkill(); // Kakashi Kamui
            yield return RecordReel(14, false, 0.04f);
            yield return CaptureKey($"{_phase}_07_sakura_heal_kamui.png");

            // 7. RAIN / WIND / ENVIRONMENT SHOWCASE (Ame Rain)
            Vector3 amePos = new Vector3(-800f, 20f, 120f);
            streamer.ForceStreamImmediate(amePos);
            amePos.y = streamer.SampleGroundHeight(amePos, 19.5f) + 0.05f;
            PlaceActor(narutoGo, amePos, 180f);
            weather?.ApplyLightingAndWeather(true);
            SetCam(cam, amePos + new Vector3(2.8f, 2.1f, -4.4f), amePos + Vector3.up * 1.1f);
            yield return RecordReel(12, false, 0.05f);
            yield return CaptureKey($"{_phase}_08_ame_rain_env.png");

            // =====================================================================
            // PART B: TRUE 0.25x SLOW-MOTION AUDIT REEL (Footwork, Combo, Rasengan, Chidori!)
            // =====================================================================
            streamer.ForceStreamImmediate(stageOrigin);
            weather?.SetTimeOfDay(14.8f, pauseCycle: true);
            PlaceActor(narutoGo,  stageOrigin + new Vector3(-2.0f, 0f, -1.2f), 90f);
            PlaceActor(sasukeGo,  stageOrigin + new Vector3( 1.6f, 0f,  0.4f), 0f);
            PlaceActor(sakuraGo,  stageOrigin + new Vector3(-6.5f, 0f,  4.0f), 0f);
            PlaceActor(kakashiGo, stageOrigin + new Vector3( 6.5f, 0f,  4.0f), 0f);
            if (dummy != null) dummy.transform.position = stageOrigin + new Vector3(0.4f, 0f, 2.0f);
            foreach (var m in party.members) { m.currentChakra = m.maxChakra; m.skillCooldown = 0f; m.ultimateCooldown = 0f; }

            // Warm up full Run blend cleanly before dropping into 0.25x slow-motion!
            party.members[0].heroController?.PlayAction("Run", 0.0f);
            yield return WaitFrames(4);

            Time.timeScale = 0.25f;
            // Slow-mo 1: Side footwork & stride audit
            for (int f = 0; f < 20; f++)
            {
                Vector3 p = stageOrigin + new Vector3(-2.0f + f * 0.18f, 0f, -1.2f);
                p.y = streamer.SampleGroundHeight(p, stageOrigin.y) + 0.03f;
                PlaceActor(narutoGo, p, 90f);
                SetCam(cam, p + new Vector3(0f, 0.95f, -3.1f), p + Vector3.up * 0.72f);
                yield return WaitFrames(2);
                yield return CaptureSeq(true);
            }
            // Slow-mo 2: Combo + Rasengan + Chidori impact audit
            PlaceActor(narutoGo, stageOrigin, 0f);
            SetCam(cam, stageOrigin + new Vector3(2.4f, 1.35f, -1.6f), stageOrigin + new Vector3(0.4f, 1.0f, 1.1f));
            combat.ExecuteSignatureSkill(party.members[0]);
            party.members[1].heroController?.PlayAction("Rasengan", 0.05f);
            party.members[1].signatureVfx?.TriggerPrimarySkill();
            for (int f = 0; f < 24; f++)
            {
                yield return WaitFrames(2);
                yield return CaptureSeq(true);
            }
            Time.timeScale = 1.0f;

            // =====================================================================
            // PART C: WIN64 PERFORMANCE BENCHMARKS (5 Required Scenarios!)
            // =====================================================================
            var perfList = new List<string>();
            var benchSpots = new (string name, Vector3 pos, Vector3 camOff, Vector3 lookOff)[]
            {
                ("Konoha",    new Vector3(0f, 2f, -135f),    new Vector3(0f, 5.5f, -11f),  new Vector3(0f, 4f, 50f)),
                ("Forest",    new Vector3(-210f, 9f, 115f),  new Vector3(10f, 9f, -18f),   new Vector3(0f, 4f, 24f)),
                ("Rain_Ame",  new Vector3(-800f, 20f, 120f), new Vector3(8f, 7f, -16f),    new Vector3(0f, 6f, 24f)),
                ("Fog_Kiri",  new Vector3(1500f, -5f, -900f),new Vector3(-14f, 12f, 22f),  new Vector3(0f, 5f, -50f)),
            };
            foreach (var b in benchSpots)
            {
                streamer.ForceStreamImmediate(b.pos);
                float gy = streamer.SampleGroundHeight(b.pos, b.pos.y) + 0.05f;
                Vector3 gp = new Vector3(b.pos.x, gy, b.pos.z);
                PlaceActor(narutoGo, gp, 0f);
                weather?.ApplyLightingAndWeather(true);
                SetCam(cam, gp + b.camOff, gp + b.lookOff);
                yield return WaitFrames(15);
                var pf = new PerfSample();
                yield return MeasurePerf(3.5f, pf);
                perfList.Add(pf.ToJson(b.name));
            }

            // Scenario 5: Group Combat + Ultimate Jutsu VFX in Konoha
            streamer.ForceStreamImmediate(stageOrigin);
            PlaceActor(narutoGo, stageOrigin, 0f);
            PlaceActor(sasukeGo, stageOrigin + new Vector3(-1.8f, 0f, -1.0f), 0f);
            PlaceActor(sakuraGo, stageOrigin + new Vector3( 1.8f, 0f, -1.0f), 0f);
            PlaceActor(kakashiGo,stageOrigin + new Vector3( 0.0f, 0f, -2.0f), 0f);
            SetCam(cam, stageOrigin + new Vector3(4.5f, 3.2f, -6.0f), stageOrigin + Vector3.up * 1.1f);
            foreach (var m in party.members) { m.currentChakra = m.maxChakra; m.skillCooldown = 0f; m.ultimateCooldown = 0f; }
            combat.ExecuteSignatureSkill(party.members[0]);
            party.members[1].signatureVfx?.TriggerPrimarySkill();
            party.members[2].signatureVfx?.TriggerPrimarySkill();
            party.members[2].signatureVfx?.TriggerSecondarySkill();
            party.members[3].signatureVfx?.TriggerPrimarySkill();
            party.members[3].signatureVfx?.TriggerSecondarySkill();
            yield return WaitFrames(6);
            var ultPerf = new PerfSample();
            yield return MeasurePerf(3.5f, ultPerf);
            perfList.Add(ultPerf.ToJson("Combat_Team7_Ultimates"));

            // Write full JSON report
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"phase\": \"{_phase}\",");
            sb.AppendLine($"  \"gpu\": \"{SystemInfo.graphicsDeviceName}\",");
            sb.AppendLine($"  \"resolution\": \"{Screen.width}x{Screen.height}\",");
            sb.AppendLine($"  \"frames1x\": {_vidFrameIdx},");
            sb.AppendLine($"  \"frames025x\": {_slowFrameIdx},");
            sb.AppendLine("  \"benchmarks\": [");
            for (int i = 0; i < perfList.Count; i++)
                sb.AppendLine("    " + perfList[i] + (i + 1 < perfList.Count ? "," : ""));
            sb.AppendLine("  ],");
            sb.AppendLine($"  \"errorCount\": {_errors.Count},");
            sb.AppendLine($"  \"warningCount\": {_warnings.Count}");
            sb.AppendLine("}");

            File.WriteAllText(Path.Combine(_outDir, $"{_phase}_report.json"), sb.ToString());
            Debug.Log($"[ANIMVFX_{_phase.ToUpper()}] Done! 1x={_vidFrameIdx}, 0.25x={_slowFrameIdx}, errors={_errors.Count}");
            yield return WaitFrames(3);
            Application.Quit(0);
        }

        void SetCam(Camera cam, Vector3 pos, Vector3 lookAt)
        {
            if (cam == null) return;
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt);
        }

        IEnumerator RecordReel(int frameCount, bool isSlow, float waitSec)
        {
            for (int i = 0; i < frameCount; i++)
            {
                yield return new WaitForSecondsRealtime(waitSec);
                yield return CaptureSeq(isSlow);
            }
        }

        IEnumerator CaptureSeq(bool isSlow)
        {
            yield return new WaitForEndOfFrame();
            string dir = isSlow ? _slowDir : _vidDir;
            int idx = isSlow ? _slowFrameIdx++ : _vidFrameIdx++;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"f_{idx:0000}.png"));
            yield return null;
        }

        IEnumerator CaptureKey(string fileName)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, fileName));
            yield return WaitFrames(2);
        }

        class PerfSample
        {
            public float avgFps, onePctLow, cpuMs, gpuMs, texVramMb;
            public long drawCalls, tris, activeParticles;
            public string ToJson(string name) =>
                $"{{ \"scenario\": \"{name}\", \"avgFps\": {avgFps:F2}, \"onePctLow\": {onePctLow:F2}, \"cpuMs\": {cpuMs:F2}, \"gpuMs\": {gpuMs:F2}, \"drawCalls\": {drawCalls}, \"tris\": {tris}, \"particles\": {activeParticles}, \"texVramMb\": {texVramMb:F1} }}";
        }

        IEnumerator MeasurePerf(float seconds, PerfSample dst)
        {
            var dts = new List<float>(512);
            var cpuList = new List<float>(512);
            var gpuList = new List<float>(512);
            FrameTiming[] ft = new FrameTiming[1];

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

                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, ft) > 0)
                {
                    if (ft[0].cpuFrameTime > 0 && ft[0].cpuFrameTime < 500) cpuList.Add((float)ft[0].cpuFrameTime);
                    if (ft[0].gpuFrameTime > 0 && ft[0].gpuFrameTime < 500) gpuList.Add((float)ft[0].gpuFrameTime);
                }
            }

            if (dts.Count > 0)
            {
                float sum = 0f; foreach (var d in dts) sum += d;
                dst.avgFps = dts.Count / Mathf.Max(0.0001f, sum);
                dts.Sort();
                dst.onePctLow = 1f / Mathf.Max(0.0001f, dts[Mathf.Clamp((int)(dts.Count * 0.99f), 0, dts.Count - 1)]);
            }
            dst.cpuMs = Avg(cpuList, 1000f / Mathf.Max(1f, dst.avgFps));
            dst.gpuMs = Avg(gpuList, 0f);
            dst.drawCalls = drawRec.Valid ? drawRec.LastValue : 0;
            dst.tris      = triRec.Valid ? triRec.LastValue : 0;
            dst.texVramMb = texRec.Valid ? (texRec.LastValue / (1024f * 1024f)) : (Texture.currentTextureMemory / (1024f * 1024f));

            long pCount = 0;
            var psAll = FindObjectsOfType<ParticleSystem>();
            for (int i = 0; i < psAll.Length; i++) pCount += psAll[i].particleCount;
            dst.activeParticles = pCount;
        }

        static float Avg(List<float> list, float fallback)
        {
            if (list.Count == 0) return fallback;
            float s = 0f; for (int i = 0; i < list.Count; i++) s += list[i];
            return s / list.Count;
        }

        static IEnumerator WaitFrames(int n) { for (int i = 0; i < n; i++) yield return null; }
    }
}
