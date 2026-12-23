using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.Quests;
using NarutoGame.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Mandatory Current-Build Honest Visual Diagnosis Capture (-vsdiag):
    /// Captures crisp 1920x1080 screenshots (Close-up Face, Full Body Front/3-4/Side, Konoha Main Street,
    /// Wide Konoha Panorama + Hokage Cliff, Forest of Death, Suna Village, Team 7 Combat/Signatures)
    /// PLUS an uncut continuous gameplay walkthrough reel for brutally honest comparison against Genshin standards!
    /// </summary>
    public sealed class VerticalSliceDiagnosisRunner : MonoBehaviour
    {
        static bool _bootstrapped;
        string _outDir;
        string _tag = "before";
        int _frameIdx;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_bootstrapped) return;
            var args = Environment.GetCommandLineArgs();
            bool enabled = false;
            string outDir = Path.Combine(Application.persistentDataPath, "VSDiagnosis");
            string tag = "before";
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-vsdiag", StringComparison.OrdinalIgnoreCase)) enabled = true;
                else if (string.Equals(args[i], "-vsout", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) outDir = args[i + 1];
                else if (string.Equals(args[i], "-vstag", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) tag = args[i + 1];
            }
            if (!enabled) return;
            _bootstrapped = true;

            var go = new GameObject("VerticalSliceDiagnosisRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<VerticalSliceDiagnosisRunner>();
            r._outDir = outDir;
            r._tag = tag;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_outDir);
            string vidDir = Path.Combine(_outDir, $"{_tag}_uncut_frames");
            Directory.CreateDirectory(vidDir);

            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Medium);
            yield return WaitFrames(8);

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

            Vector3 stage = new Vector3(0f, 2f, -135f);
            streamer.ForceStreamImmediate(stage);
            stage.y = streamer.SampleGroundHeight(stage, 1.5f) + 0.02f;
            weather?.SetTimeOfDay(15.2f, pauseCycle: true);

            GameObject naruto  = party.members[0].actorObject;
            GameObject sasuke  = party.members[1].actorObject;
            GameObject sakura  = party.members[2].actorObject;
            GameObject kakashi = party.members[3].actorObject;

            void Place(GameObject go, Vector3 pos, float yaw)
            {
                var cc = go.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (cc != null) cc.enabled = true;
            }

            Place(naruto,  stage, 0f);
            Place(sasuke,  stage + new Vector3(-6f, 0f, 4f), 15f);
            Place(sakura,  stage + new Vector3( 6f, 0f, 4f), -15f);
            Place(kakashi, stage + new Vector3(-8f, 0f, 6f), 20f);
            party.members[0].heroController?.PlayAction("Idle", 0.02f);
            yield return WaitFrames(6);

            // 1. 1920x1080 CLOSE-UP FACE PORTRAIT (Front 3/4)
            SetCam(cam, stage + new Vector3(0.28f, 1.50f, 0.72f), stage + new Vector3(0f, 1.46f, 0f));
            yield return WaitFrames(4);
            yield return Snap($"{_tag}_01_closeup_face_1080p.png");

            // 2. 1920x1080 FULL BODY (Front 3/4 + Side Profile)
            SetCam(cam, stage + new Vector3(0.95f, 1.05f, 2.35f), stage + new Vector3(0f, 0.90f, 0f));
            yield return WaitFrames(4);
            yield return Snap($"{_tag}_02_fullbody_front_1080p.png");

            SetCam(cam, stage + new Vector3(2.15f, 1.05f, 0.15f), stage + new Vector3(0f, 0.92f, 0f));
            yield return WaitFrames(4);
            yield return Snap($"{_tag}_03_fullbody_side_1080p.png");

            // 3. 1920x1080 KONOHA MAIN STREET & WIDE PANORAMA (Gate -> Avenue -> Hokage Mansion -> Hokage Rock)
            SetCam(cam, stage + new Vector3(0f, 2.2f, -12.5f), stage + new Vector3(0f, 4.5f, 75f));
            yield return WaitFrames(4);
            yield return Snap($"{_tag}_04_konoha_main_street_1080p.png");

            SetCam(cam, stage + new Vector3(-16f, 14f, -38f), stage + new Vector3(0f, 14f, 140f));
            yield return WaitFrames(4);
            yield return Snap($"{_tag}_05_konoha_panorama_hokage_1080p.png");

            // UNCUT CONTINUOUS WALKTHROUGH REEL PART 1: Running up Konoha Main Avenue
            party.members[0].heroController?.PlayAction("Run", 0.05f);
            for (int f = 0; f < 36; f++)
            {
                float u = f / 35f;
                Vector3 p = Vector3.Lerp(stage + new Vector3(0f, 0f, -14f), stage + new Vector3(0f, 0f, 42f), u);
                p.y = streamer.SampleGroundHeight(p, stage.y) + 0.02f;
                Place(naruto, p, 0f);
                SetCam(cam, p + new Vector3(1.2f, 2.2f, -4.8f), p + new Vector3(0f, 1.3f, 8f));
                yield return WaitFrames(2);
                yield return RecordFrame(vidDir);
            }

            // 4. 1920x1080 TEAM 7 SIGNATURE COMBAT IN KONOHA
            Vector3 arena = stage + new Vector3(0f, 0f, 10f);
            arena.y = streamer.SampleGroundHeight(arena, stage.y) + 0.02f;
            Place(naruto,  arena, 0f);
            Place(sasuke,  arena + new Vector3(-2.1f, 0f, -0.5f), 10f);
            Place(sakura,  arena + new Vector3( 2.1f, 0f, -0.5f), -10f);
            Place(kakashi, arena + new Vector3( 0.0f, 0f, -2.2f), 0f);
            var dummy = quests.SpawnEnemy("Kabuto", "Đối Thủ Kiểm Thử", EnemyTier.EliteJonin, ChakraElement.Fire, 5, 9000f, 10f, arena + new Vector3(0f, 0f, 2.2f), "diag_dummy", 0, 0);
            if (dummy != null) { dummy.moveSpeed = 0f; dummy.attackRange = 0.05f; dummy.detectRange = 0f; }

            foreach (var m in party.members) { m.currentChakra = m.maxChakra; m.skillCooldown = 0f; m.ultimateCooldown = 0f; }
            SetCam(cam, arena + new Vector3(3.4f, 2.0f, -4.6f), arena + new Vector3(0f, 1.1f, 1.4f));
            combat.ExecuteSignatureSkill(party.members[0]); // Rasengan
            party.members[1].heroController?.PlayAction("Rasengan", 0.05f);
            party.members[1].signatureVfx?.TriggerPrimarySkill();
            party.members[2].heroController?.PlayAction("Combo3", 0.05f);
            party.members[2].signatureVfx?.TriggerPrimarySkill();
            party.members[3].heroController?.PlayAction("Rasengan", 0.05f);
            party.members[3].signatureVfx?.TriggerPrimarySkill();
            for (int f = 0; f < 18; f++)
            {
                yield return WaitFrames(2);
                yield return RecordFrame(vidDir);
                if (f == 7) yield return Snap($"{_tag}_06_team7_signatures_1080p.png");
            }

            // 5. 1920x1080 FOREST OF DEATH + CONTINUOUS REEL PART 2
            Vector3 forest = new Vector3(-210f, 10f, 115f);
            streamer.ForceStreamImmediate(forest);
            forest.y = streamer.SampleGroundHeight(forest, 9f) + 0.04f;
            Place(naruto, forest, 35f);
            weather?.ApplyLightingAndWeather(true);
            party.members[0].heroController?.PlayAction("Run", 0.05f);
            for (int f = 0; f < 22; f++)
            {
                Vector3 p = forest + new Vector3(f * 0.45f, 0f, f * 0.65f);
                p.y = streamer.SampleGroundHeight(p, forest.y) + 0.04f;
                Place(naruto, p, 35f);
                SetCam(cam, p + new Vector3(-3.8f, 2.4f, -4.6f), p + new Vector3(2f, 1.4f, 4f));
                yield return WaitFrames(2);
                yield return RecordFrame(vidDir);
                if (f == 10) yield return Snap($"{_tag}_07_forest_of_death_1080p.png");
            }

            // 6. 1920x1080 SUNAGAKURE (ANOTHER VILLAGE) + CONTINUOUS REEL PART 3
            Vector3 suna = new Vector3(-1500f, 18f, -1200f);
            streamer.ForceStreamImmediate(suna);
            suna.y = streamer.SampleGroundHeight(suna, 16f) + 0.05f;
            Place(naruto, suna, 0f);
            weather?.ApplyLightingAndWeather(true);
            party.members[0].heroController?.PlayAction("Run", 0.05f);
            for (int f = 0; f < 22; f++)
            {
                Vector3 p = suna + new Vector3(0f, 0f, f * 0.65f);
                p.y = streamer.SampleGroundHeight(p, suna.y) + 0.05f;
                Place(naruto, p, 0f);
                SetCam(cam, p + new Vector3(3.2f, 2.8f, -6.2f), p + new Vector3(0f, 2.2f, 12f));
                yield return WaitFrames(2);
                yield return RecordFrame(vidDir);
                if (f == 10) yield return Snap($"{_tag}_08_suna_village_1080p.png");
            }

            Debug.Log($"[VSDIAG_{_tag.ToUpper()}] Completed! Total uncut frames={_frameIdx}");
            yield return WaitFrames(3);
            Application.Quit(0);
        }

        void SetCam(Camera cam, Vector3 pos, Vector3 look)
        {
            if (cam == null) return;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
        }

        IEnumerator Snap(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, name));
            yield return WaitFrames(2);
        }

        IEnumerator RecordFrame(string dir)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"f_{_frameIdx++:0000}.png"));
            yield return null;
        }

        static IEnumerator WaitFrames(int n) { for (int i = 0; i < n; i++) yield return null; }
    }
}
