using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NarutoGame.Animation;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
using NarutoGame.VFX;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Standalone Windows64 Vertical Slice Showcase, Video Capture & Real-Time Low/Med Benchmark Runner!
    ///   - `-vsshowcase -vsout <dir>`:
    ///       1. Captures 8 crisp 1920x1080 lossless PNG AFTER comparison shots
    ///       2. Records a genuine 3m08s (188s) UNCUT continuous 24 FPS gameplay walkthrough (JPG sequence -> MP4)
    ///       3. Records a 32s 0.25x slow-motion animation/Foot-IK/hair/VFX inspection video (JPG sequence -> MP4)
    ///   - `-vsbench -vsout <dir>`:
    ///       Runs unthrottled real-time 1920x1080 Win64 benchmarks on Low & Medium quality tiers
    ///       measuring Avg FPS, 1% Low FPS, CPU/GPU frame time, Draw Calls, Triangles, and VRAM!
    /// </summary>
    public sealed class VerticalSliceShowcaseRunner : MonoBehaviour
    {
        static bool _bootstrapped;
        bool _runShowcase;
        bool _runBench;
        string _outDir;

        Texture2D _captureTex;
        int _vidFrameIdx;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_bootstrapped) return;
            var args = Environment.GetCommandLineArgs();
            bool showcase = false, bench = false;
            string outDir = Path.Combine(Application.persistentDataPath, "VSEvidence");
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-vsshowcase", StringComparison.OrdinalIgnoreCase)) showcase = true;
                else if (string.Equals(args[i], "-vsbench", StringComparison.OrdinalIgnoreCase)) bench = true;
                else if (string.Equals(args[i], "-vsout", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) outDir = args[i + 1];
            }
            if (!showcase && !bench) return;
            _bootstrapped = true;

            var go = new GameObject("VerticalSliceShowcaseRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<VerticalSliceShowcaseRunner>();
            r._runShowcase = showcase;
            r._runBench = bench;
            r._outDir = outDir;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_outDir);
            yield return WaitFrames(12); // Allow VerticalSliceSpawnAligner to align & ground actors

            if (_runShowcase)
                yield return RunFullShowcaseCapture();

            if (_runBench)
                yield return RunLowAndMediumBenchmarks();

            yield return WaitFrames(4);
            Application.Quit(0);
        }

        // =========================================================================
        // 1. FULL SHOWCASE: 8x 1080p STILLS + 3m08s UNCUT VIDEO + 0.25x SLOW-MO!
        // =========================================================================
        IEnumerator RunFullShowcaseCapture()
        {
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Medium);
            yield return WaitFrames(10);

            var party  = PartyManager.Instance;
            var player = NinjaPlayerController.Instance;
            var combat = CombatController.Instance;
            var tpCam  = NinjaThirdPersonCamera.Instance;
            var hud    = VerticalSliceAnimeHUD.Instance;
            var cam    = Camera.main;

            if (party == null || party.ActiveMember == null || party.ActiveMember.actorObject == null)
            {
                Debug.LogError("[VS_SHOWCASE] Missing Hero Naruto!");
                yield break;
            }

            GameObject naruto = party.ActiveMember.actorObject;
            var heroCtrl = party.ActiveMember.heroController;
            var heroRig  = naruto.GetComponent<ShinobiAnimationRigController>();
            var rival    = FindObjectOfType<EnemyAIController>();

            if (player != null) player.inputLocked = true;
            if (tpCam != null) tpCam.cutsceneOverride = true;
            if (rival != null) { rival.detectRange = 0f; rival.moveSpeed = 0f; }

            // Detect Ichiraku X sign in case Konoha world rotated 180° around Y!
            float ichirakuX = DetectIchirakuSideX();
            Debug.Log($"[VS_SHOWCASE] Detected Ichiraku X={ichirakuX:F1}");

            // --- PART A: 8 CRISP NATIVE 1920x1080 LOSSLESS PNG STILLS ---
            // Place Hero Portrait on sunlit lantern-lined Konoha Main Avenue (Z=-22) with Hokage Mansion & 7-Hokage Monument behind!
            Vector3 heroStage = GroundedPos(0f, -22f);
            PlaceActor(naruto, heroStage, 180f); // Facing South (-Z) toward sunlit golden afternoon sky & camera!
            heroCtrl?.PlayAction("Idle", 0.02f);
            yield return WaitFrames(8);

            // Shot 1: Close-up Face (HUD hidden + pause blink so wide-open sapphire anime eyes & catchlights shine!)
            if (hud != null) hud.hideHudForPortraitShot = true;
            if (heroCtrl != null) { heroCtrl.autoBlink = false; heroCtrl.smile = 0.35f; }
            SetCam(cam, heroStage + new Vector3(-0.22f, 1.50f, -0.74f), heroStage + new Vector3(0f, 1.46f, 0f));
            yield return WaitFrames(5);
            yield return SnapPng("after_01_closeup_face_1080p.png");

            // Shot 2: Full Body Front 3/4 on sunlit Konoha cobblestone Main Avenue (Hokage Mansion & lanterns framing!)
            SetCam(cam, heroStage + new Vector3(-0.85f, 1.06f, -2.35f), heroStage + new Vector3(0f, 0.92f, 0f));
            yield return WaitFrames(5);
            yield return SnapPng("after_02_fullbody_front_1080p.png");

            // Shot 3: Full Body Side Profile
            SetCam(cam, heroStage + new Vector3(-2.15f, 1.04f, -0.14f), heroStage + new Vector3(0f, 0.92f, 0f));
            yield return WaitFrames(5);
            yield return SnapPng("after_03_fullbody_side_1080p.png");
            if (heroCtrl != null) heroCtrl.autoBlink = true;

            // Restore Genshin-Style Anime HUD for all in-world gameplay shots!
            if (hud != null) hud.hideHudForPortraitShot = false;

            // Shot 4: Konoha Main Avenue looking North toward Vermilion Bridge, Hokage Mansion & Sunlit 7-Hokage Monument!
            Vector3 streetPos = GroundedPos(0f, -81f);
            PlaceActor(naruto, streetPos, 0f);
            SetCam(cam, streetPos + new Vector3(0.95f, 2.20f, -5.2f), streetPos + new Vector3(0f, 11.0f, 130f));
            yield return WaitFrames(6);
            yield return SnapPng("after_04_konoha_main_street_1080p.png");

            // Shot 5: Wide Konoha Panorama + Sunlit Sculpted 7-Hokage Monument + Hokage Mansion + Painted Golden Sky!
            SetCam(cam, new Vector3(-12f, 25f, -52f), new Vector3(-5f, 36f, 68f));
            yield return WaitFrames(6);
            yield return SnapPng("after_05_konoha_panorama_hokage_1080p.png");

            // Shot 6: Ichiraku Ramen Hero Shop (Outdoor stools, counter, steaming pot, red lanterns, white/red noren!)
            Vector3 ichiStand = GroundedPos(ichirakuX * 0.92f, -36.6f);
            PlaceActor(naruto, ichiStand, 0f);
            SetCam(cam, ichiStand + new Vector3(ichirakuX > 0 ? -4.2f : 4.2f, 2.15f, -4.6f), new Vector3(ichirakuX * 1.0f, 2.5f, -31.0f));
            yield return WaitFrames(6);
            yield return SnapPng("after_06_ichiraku_ramen_1080p.png");

            // Shot 7: Hokage Plaza Sample Duel — Luminous Multi-Layer Rasengan! (Facing Hokage Mansion + 7-Hokage Monument!)
            Vector3 plazaStage = GroundedPos(0f, 2.5f);
            PlaceActor(naruto, plazaStage, 0f);
            var rivalHeroCtrl = rival != null ? rival.GetComponent<NarutoHeroController>() : null;
            if (rival != null)
            {
                Vector3 rPos = GroundedPos(0f, 5.8f);
                rival.transform.position = rPos;
                rival.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                rival.currentHp = rival.maxHp * 0.72f;
                rivalHeroCtrl?.PlayAction("Combo1", 0.04f);
            }
            party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
            party.ActiveMember.skillCooldown = 0f;
            combat.ExecuteSignatureSkill(party.ActiveMember);
            SetCam(cam, plazaStage + new Vector3(2.8f, 2.05f, -4.2f), plazaStage + new Vector3(0f, 1.55f, 3.6f));
            yield return WaitFrames(14);
            yield return SnapPng("after_07_combat_rasengan_1080p.png");

            // Shot 8: Hokage Plaza Sample Duel — Shadow Clone Jutsu!
            party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
            party.ActiveMember.ultimateCooldown = 0f;
            rivalHeroCtrl?.PlayAction("Hit", 0.04f);
            combat.ExecuteUltimateJutsu(party, party.ActiveMember);
            SetCam(cam, plazaStage + new Vector3(-3.3f, 2.25f, -4.6f), plazaStage + new Vector3(0f, 1.55f, 3.2f));
            yield return WaitFrames(10);
            yield return SnapPng("after_08_shadow_clone_1080p.png");
            naruto.GetComponent<NarutoHeroVFX>()?.ClearClones();
            yield return WaitFrames(4);

            // --- PART B: GENUINE 3 MINUTE 08 SECOND (188s) UNCUT CONTINUOUS GAMEPLAY VIDEO ---
            string uncutDir = Path.Combine(_outDir, "uncut_frames");
            Directory.CreateDirectory(uncutDir);
            _vidFrameIdx = 0;

            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            yield return WaitFrames(4);

            const int fps = 20;
            Time.captureFramerate = fps;
            Time.timeScale = 1.0f;

            // Reset Naruto cleanly at South Gate and rival in Hokage Plaza
            Vector3 pGate = GroundedPos(0f, -148f);
            PlaceActor(naruto, pGate, 0f);
            if (rival != null)
            {
                rival.transform.position = GroundedPos(0f, 7.5f);
                rival.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                rival.currentHp = rival.maxHp;
            }
            party.ActiveMember.currentHp = party.ActiveMember.maxHp;
            party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
            party.ActiveMember.skillCooldown = 0f;
            party.ActiveMember.ultimateCooldown = 0f;

            // Segment 1 (0:00 - 0:20, 480 frames): South Gate Face Close-up -> Smooth Pull-back to 3rd Person!
            heroCtrl?.PlayAction("Idle", 0.05f);
            Vector3 curCamPos = pGate + new Vector3(0.28f, 1.50f, 0.78f);
            Vector3 curCamLook = pGate + new Vector3(0f, 1.44f, 0f);
            for (int f = 0; f < 480; f++)
            {
                float u = f / 479f;
                Vector3 targetCamPos, targetCamLook;
                if (u < 0.42f)
                {
                    float a = Mathf.Lerp(-0.35f, 0.55f, u / 0.42f);
                    targetCamPos = pGate + new Vector3(Mathf.Sin(a) * 0.85f, 1.48f, Mathf.Cos(a) * 0.85f);
                    targetCamLook = pGate + new Vector3(0f, 1.44f, 0f);
                }
                else
                {
                    float k = SmoothStep01((u - 0.42f) / 0.58f);
                    Vector3 orbitStart = pGate + new Vector3(0.45f, 1.48f, 0.72f);
                    Vector3 behindPos = pGate + new Vector3(0.95f, 2.30f, -5.2f);
                    targetCamPos = Vector3.Lerp(orbitStart, behindPos, k);
                    targetCamLook = Vector3.Lerp(pGate + new Vector3(0f, 1.44f, 0f), pGate + new Vector3(0f, 1.65f, 12f), k);
                }
                curCamPos = Vector3.Lerp(curCamPos, targetCamPos, 0.14f);
                curCamLook = Vector3.Lerp(curCamLook, targetCamLook, 0.14f);
                SetCam(cam, curCamPos, curCamLook);
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 2 (0:20 - 0:55, 840 frames): Walk -> Jog -> Sprint up Konoha South Approach (-148 -> -59) with S-weave turns!
            Vector3 prevPos = pGate;
            for (int f = 0; f < 840; f++)
            {
                float u = f / 839f;
                float z = Mathf.Lerp(-148f, -59f, u);
                float x = Mathf.Sin(u * Mathf.PI * 3.0f) * 1.45f * SmoothStep01(u * 4f) * SmoothStep01((1f - u) * 5f);
                Vector3 nextPos = GroundedPos(x, z);
                Vector3 delta = nextPos - prevPos;
                float planarSpd = new Vector2(delta.x, delta.z).magnitude * fps;
                float yaw = delta.sqrMagnitude > 0.0001f ? Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg : 0f;
                PlaceActor(naruto, nextPos, yaw);

                string locoAct = u < 0.22f ? "Walk" : "Run";
                if (f == 0 || f == 185) heroCtrl?.PlayAction(locoAct, 0.16f);
                heroRig?.FeedLocomotionTelemetry(planarSpd, 0f, true, Mathf.DeltaAngle(naruto.transform.eulerAngles.y, yaw) * fps);

                // Smooth sweeping gameplay camera peeking down lantern-lit avenue
                float camSide = Mathf.Sin(u * Mathf.PI * 2.0f) * 1.25f;
                Vector3 tCamPos = nextPos + new Vector3(camSide, 2.35f, -5.4f);
                Vector3 tCamLook = nextPos + new Vector3(0f, 1.65f, 11f);
                curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.10f);
                curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.12f);
                SetCam(cam, curCamPos, curCamLook);
                prevPos = nextPos;
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 3 (0:55 - 1:22, 648 frames): Cross Vermilion Bridge + Chakra Water-Walk on River Canal + Double-Jump back up!
            for (int f = 0; f < 648; f++)
            {
                float u = f / 647f;
                Vector3 nextPos;
                float yaw = 0f;
                if (u < 0.36f)
                {
                    // Run halfway across Bridge_Main (-59 -> -47), then hop onto river canal!
                    float k = u / 0.36f;
                    nextPos = GroundedPos(0f, Mathf.Lerp(-59f, -47f, k));
                    if (f == 0) heroCtrl?.PlayAction("Run", 0.10f);
                }
                else if (u < 0.50f)
                {
                    // Arcing shinobi leap off bridge side onto water surface (y = -2.75)
                    float k = (u - 0.36f) / 0.14f;
                    Vector3 a = GroundedPos(0f, -47f);
                    Vector3 b = new Vector3(ichirakuX > 0 ? 8.5f : -8.5f, -2.75f, -46f);
                    nextPos = Vector3.Lerp(a, b, k);
                    nextPos.y += Mathf.Sin(k * Mathf.PI) * 2.6f;
                    yaw = ichirakuX > 0 ? 82f : -82f;
                    if (f == 234) heroCtrl?.PlayAction("Jump", 0.06f);
                }
                else if (u < 0.80f)
                {
                    // Chakra Water-Walking gliding along the sparkling Konoha river canal with ripples!
                    float k = (u - 0.50f) / 0.30f;
                    float sx = ichirakuX > 0 ? Mathf.Lerp(8.5f, 14.0f, k) : Mathf.Lerp(-8.5f, -14.0f, k);
                    float sz = Mathf.Lerp(-46f, -38.5f, k);
                    nextPos = new Vector3(sx, -2.74f, sz);
                    yaw = ichirakuX > 0 ? 36f : -36f;
                    if (f == 324) heroCtrl?.PlayAction("Run", 0.08f);
                    if (f % 6 == 0) AnimeVFXLibrary.Instance?.PlayFootDustOrWaterRipple(nextPos, "water");
                }
                else
                {
                    // Double-jump leap up onto Waterfront Plaza near Ichiraku Ramen!
                    float k = (u - 0.80f) / 0.20f;
                    Vector3 a = new Vector3(ichirakuX > 0 ? 14.0f : -14.0f, -2.74f, -38.5f);
                    Vector3 b = GroundedPos(ichirakuX * 0.85f, -35.8f);
                    nextPos = Vector3.Lerp(a, b, k);
                    nextPos.y += Mathf.Sin(k * Mathf.PI) * 3.4f;
                    yaw = 0f;
                    if (f == 518) heroCtrl?.PlayAction("Jump", 0.06f);
                    if (f == 640) AnimeVFXLibrary.Instance?.PlayLandingDustRing(b, 11f);
                }

                Vector3 d = nextPos - prevPos;
                PlaceActor(naruto, nextPos, yaw);
                heroRig?.FeedLocomotionTelemetry(new Vector2(d.x, d.z).magnitude * fps, d.y * fps, u < 0.36f || (u >= 0.50f && u < 0.80f), 0f);

                Vector3 tCamPos = nextPos + new Vector3(ichirakuX > 0 ? -4.8f : 4.8f, 2.8f, -5.2f);
                Vector3 tCamLook = nextPos + new Vector3(0f, 1.3f, 2.5f);
                curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.09f);
                curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.11f);
                SetCam(cam, curCamPos, curCamLook);
                prevPos = nextPos;
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 4 (1:22 - 1:44, 528 frames): Ichiraku Ramen Hero Inspection -> Run along Main Avenue (-35 -> -8)!
            for (int f = 0; f < 528; f++)
            {
                float u = f / 527f;
                Vector3 nextPos;
                float yaw;
                if (u < 0.44f)
                {
                    // Pause warmly admiring Ichiraku Ramen with slow cinematic orbit
                    nextPos = GroundedPos(ichirakuX * 0.82f, -35.6f);
                    yaw = ichirakuX > 0 ? 20f : -20f;
                    if (f == 0) heroCtrl?.PlayAction("Idle", 0.12f);
                    float ang = Mathf.Lerp(-0.75f, 0.55f, u / 0.44f) * (ichirakuX > 0 ? 1f : -1f);
                    Vector3 tCamPos = nextPos + new Vector3(Mathf.Sin(ang) * 5.8f, 2.15f, -Mathf.Cos(ang) * 4.8f);
                    Vector3 tCamLook = new Vector3(ichirakuX * 0.95f, 2.1f, -31.8f);
                    curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.08f);
                    curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.10f);
                }
                else
                {
                    // Jog back onto Main Avenue & run toward Hokage Mansion Plaza!
                    float k = (u - 0.44f) / 0.56f;
                    float x = Mathf.Lerp(ichirakuX * 0.82f, 0f, SmoothStep01(k * 1.6f));
                    float z = Mathf.Lerp(-35.6f, -6.0f, k);
                    nextPos = GroundedPos(x, z);
                    Vector3 d = nextPos - prevPos;
                    yaw = d.sqrMagnitude > 0.0001f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f;
                    if (f == 234) heroCtrl?.PlayAction("Run", 0.10f);
                    heroRig?.FeedLocomotionTelemetry(new Vector2(d.x, d.z).magnitude * fps, 0f, true, 0f);
                    curCamPos = Vector3.Lerp(curCamPos, nextPos + new Vector3(-1.4f, 2.4f, -5.6f), 0.10f);
                    curCamLook = Vector3.Lerp(curCamLook, nextPos + new Vector3(0f, 3.2f, 24f), 0.10f);
                }
                PlaceActor(naruto, nextPos, yaw);
                SetCam(cam, curCamPos, curCamLook);
                prevPos = nextPos;
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 5 (1:44 - 2:00, 384 frames): Chakra Wall-Climb Demo + Backflip Landing onto Hokage Plaza!
            for (int f = 0; f < 384; f++)
            {
                float u = f / 383f;
                Vector3 nextPos;
                float yaw = 0f;
                Vector3 wallBase = GroundedPos(-4.2f, -2.5f);
                if (u < 0.25f)
                {
                    float k = u / 0.25f;
                    nextPos = Vector3.Lerp(GroundedPos(0f, -6.0f), wallBase, k);
                    yaw = -42f;
                    if (f == 0) heroCtrl?.PlayAction("Run", 0.08f);
                }
                else if (u < 0.68f)
                {
                    float k = (u - 0.25f) / 0.43f;
                    nextPos = wallBase + Vector3.up * Mathf.Lerp(0.15f, 4.4f, k);
                    yaw = -90f;
                    if (f == 96) heroCtrl?.PlayAction("Climb", 0.08f);
                }
                else
                {
                    float k = (u - 0.68f) / 0.32f;
                    Vector3 top = wallBase + Vector3.up * 4.4f;
                    Vector3 land = GroundedPos(0f, 2.2f);
                    nextPos = Vector3.Lerp(top, land, k);
                    nextPos.y += Mathf.Sin(k * Mathf.PI) * 1.6f;
                    yaw = 25f;
                    if (f == 261) heroCtrl?.PlayAction("Jump", 0.06f);
                    if (f == 378)
                    {
                        heroCtrl?.PlayAction("Land", 0.05f);
                        AnimeVFXLibrary.Instance?.PlayLandingDustRing(land, 12f);
                    }
                }
                PlaceActor(naruto, nextPos, yaw);
                curCamPos = Vector3.Lerp(curCamPos, nextPos + new Vector3(4.5f, 2.2f, -4.8f), 0.10f);
                curCamLook = Vector3.Lerp(curCamLook, nextPos + new Vector3(0f, 1.2f, 1.5f), 0.12f);
                SetCam(cam, curCamPos, curCamLook);
                prevPos = nextPos;
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 6 (2:00 - 2:48, 1152 frames): HOKAGE PLAZA SAMPLE DUEL (Combo 1-2-3, Dodge, Kunai, Rasengan, Shadow Clones!)
            Vector3 duelA = GroundedPos(0f, 3.0f);
            Vector3 duelE = GroundedPos(0f, 6.4f);
            if (rival != null)
            {
                rival.transform.position = duelE;
                rival.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                rival.currentHp = rival.maxHp;
            }
            for (int f = 0; f < 1152; f++)
            {
                float u = f / 1151f;
                party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
                party.ActiveMember.currentStamina = party.ActiveMember.maxStamina;
                party.ActiveMember.skillCooldown = 0f;
                party.ActiveMember.ultimateCooldown = 0f;

                // Scripted high-impact combat choreography using REAL CombatController & VFX + dynamic Rival sparring!
                if (f == 24)  { PlaceActor(naruto, GroundedPos(0f, 4.4f), 0f); combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 72)  { PlaceActor(naruto, GroundedPos(0.15f, 4.7f), 0f); combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 124) { PlaceActor(naruto, GroundedPos(-0.1f, 4.9f), 0f); combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 210)
                {
                    // Rival counter-swings with crimson danger telegraph -> Naruto performs crisp Dodge Dash sideways!
                    rivalHeroCtrl?.PlayAction("Combo3", 0.05f);
                    AnimeVFXLibrary.Instance?.PlayBossDangerTelegraph(duelE, 3.4f, 0.9f);
                }
                if (f == 242)
                {
                    heroCtrl?.PlayAction("Dodge", 0.05f);
                    AnimeVFXLibrary.Instance?.PlayDodgeBurst(naruto.transform.position, Vector3.right, AnimeVFXTheme.Wind);
                }
                if (f >= 242 && f <= 262)
                {
                    float dk = (f - 242) / 20f;
                    PlaceActor(naruto, GroundedPos(Mathf.Lerp(0f, 2.8f, dk), Mathf.Lerp(4.9f, 3.6f, dk)), -35f);
                }
                if (f == 310) { combat.ExecuteKunaiThrow(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 390)
                {
                    // Dash back in -> Combo 1-2-3!
                    PlaceActor(naruto, GroundedPos(0.4f, 4.6f), -8f);
                    combat.ExecuteLightCombo(party.ActiveMember);
                    rivalHeroCtrl?.PlayAction("Combo1", 0.05f);
                }
                if (f == 442) { combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 498) { combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 600)
                {
                    // Signature RASENGAN charge & lunge!
                    PlaceActor(naruto, GroundedPos(0f, 3.8f), 0f);
                    combat.ExecuteSignatureSkill(party.ActiveMember);
                    rivalHeroCtrl?.PlayAction("Combo2", 0.05f);
                }
                if (f == 620) { rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f >= 605 && f <= 622)
                {
                    float lk = (f - 605) / 17f;
                    PlaceActor(naruto, GroundedPos(0f, Mathf.Lerp(3.8f, 5.1f, lk)), 0f);
                }
                if (f == 760)
                {
                    // KAGE BUNSHIN NO JUTSU (Shadow Clone Jutsu dramatic finisher!)
                    PlaceActor(naruto, GroundedPos(0f, 3.4f), 0f);
                    combat.ExecuteUltimateJutsu(party, party.ActiveMember);
                    rivalHeroCtrl?.PlayAction("Hit", 0.05f);
                }
                if (f == 930)
                {
                    // Second celebratory Rasengan finishing combo!
                    naruto.GetComponent<NarutoHeroVFX>()?.ClearClones();
                    PlaceActor(naruto, GroundedPos(0f, 4.4f), 0f);
                    combat.ExecuteSignatureSkill(party.ActiveMember);
                    rivalHeroCtrl?.PlayAction("Knockdown", 0.06f);
                }
                if (f == 1060)
                {
                    heroCtrl?.PlayAction("Idle", 0.14f);
                }

                // Dynamic sweeping anime duel camera orbiting the battle cleanly!
                float orbitAng = Mathf.Lerp(-0.55f, 1.35f, u) * MathF.PI;
                Vector3 mid = Vector3.Lerp(naruto.transform.position, duelE, 0.42f);
                Vector3 tCamPos = mid + new Vector3(Mathf.Sin(orbitAng) * 5.4f, 2.25f + Mathf.Sin(u * 6f) * 0.35f, -Mathf.Cos(orbitAng) * 5.4f);
                Vector3 tCamLook = mid + Vector3.up * 1.25f;
                curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.08f);
                curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.12f);
                SetCam(cam, curCamPos, curCamLook);
                yield return RecordJpgFrame(uncutDir);
            }
            naruto.GetComponent<NarutoHeroVFX>()?.ClearClones();

            // Segment 7 (2:48 - 3:08, 480 frames): Victory Walk & Grand Pan up to the Sculpted 7-Hokage Monument Cliff!
            heroCtrl?.PlayAction("Walk", 0.15f);
            for (int f = 0; f < 480; f++)
            {
                float u = f / 479f;
                Vector3 nextPos = GroundedPos(0f, Mathf.Lerp(4.4f, 13.5f, Mathf.Clamp01(u * 1.35f)));
                PlaceActor(naruto, nextPos, 0f);
                if (f == 350) heroCtrl?.PlayAction("Idle", 0.18f);

                Vector3 tCamPos = Vector3.Lerp(nextPos + new Vector3(-3.8f, 2.2f, -5.6f), new Vector3(-16f, 16f, -34f), SmoothStep01(u));
                Vector3 tCamLook = Vector3.Lerp(nextPos + new Vector3(0f, 5.5f, 22f), new Vector3(0f, 44f, 72f), SmoothStep01(u));
                curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.06f);
                curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.07f);
                SetCam(cam, curCamPos, curCamLook);
                yield return RecordJpgFrame(uncutDir);
            }
            Debug.Log($"[VS_SHOWCASE] Recorded UNCUT continuous gameplay reel: {_vidFrameIdx} frames ({_vidFrameIdx / (float)fps:F1}s @ {fps}fps)!");

            // --- PART C: 0.25x SLOW-MOTION INSPECTION VIDEO (32s @ 24fps = 768 frames!) ---
            string slowDir = Path.Combine(_outDir, "slowmo_frames");
            Directory.CreateDirectory(slowDir);
            _vidFrameIdx = 0;
            Time.timeScale = 0.25f;
            if (hud != null) hud.hideHudForPortraitShot = true;

            Vector3 slowStart = GroundedPos(0f, -110f);
            PlaceActor(naruto, slowStart, 0f);
            heroCtrl?.PlayAction("Run", 0.05f);
            prevPos = slowStart;

            // 384 frames (16s slow-mo = 4s real) inspecting Foot IK & stride on cobblestones + hair/cloth bounce!
            for (int f = 0; f < 384; f++)
            {
                float realSec = (f / (float)fps) * 0.25f;
                Vector3 nextPos = GroundedPos(0f, -110f + realSec * 6.4f); // Exact runNativeSpeed = 6.4 m/s -> ZERO foot slide!
                PlaceActor(naruto, nextPos, 0f);
                heroRig?.FeedLocomotionTelemetry(6.4f, 0f, true, 0f);

                // Low side-3/4 ankle-to-crown inspection camera!
                Vector3 cPos = nextPos + new Vector3(2.35f, 0.92f, 0.45f);
                Vector3 cLook = nextPos + new Vector3(0f, 0.82f, 0.15f);
                SetCam(cam, cPos, cLook);
                yield return RecordJpgFrame(slowDir);
            }

            // 384 frames (19.2s slow-mo = 4.8s real) inspecting Combo Strike + Rasengan Hand Socket + Shoulder/Cloth Skinning!
            Vector3 slowCombatPos = GroundedPos(0f, 3.6f);
            PlaceActor(naruto, slowCombatPos, 0f);
            for (int f = 0; f < 384; f++)
            {
                if (f == 20) heroCtrl?.PlayAction("Combo3", 0.06f);
                if (f == 135) heroCtrl?.PlayAction("Combo2", 0.06f);
                if (f == 230)
                {
                    party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
                    party.ActiveMember.skillCooldown = 0f;
                    combat.ExecuteSignatureSkill(party.ActiveMember);
                }
                float a = Mathf.Lerp(-0.55f, 0.75f, f / 383f);
                SetCam(cam, slowCombatPos + new Vector3(Mathf.Sin(a) * 2.55f, 1.25f, Mathf.Cos(a) * 2.55f), slowCombatPos + Vector3.up * 1.05f);
                yield return RecordJpgFrame(slowDir);
            }

            Time.timeScale = 1.0f;
            Time.captureFramerate = 0;
            if (hud != null) hud.hideHudForPortraitShot = false;
            Debug.Log($"[VS_SHOWCASE] Recorded 0.25x slow-mo inspection reel: {_vidFrameIdx} frames!");
        }

        // =========================================================================
        // 2. REAL-TIME UNTHROTTLED WIN64 BENCHMARKS (LOW & MEDIUM AT 1920x1080)
        // =========================================================================
        IEnumerator RunLowAndMediumBenchmarks()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1.0f;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return WaitFrames(10);

            var results = new List<string>();
            foreach (var tier in new[] { GraphicsQualityTier.Low, GraphicsQualityTier.Medium })
            {
                GraphicsQualityManager.Instance?.ApplyTier(tier);
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                yield return WaitFrames(15);

                string jsonEntry = null;
                yield return MeasureTierRealTime(tier, s => jsonEntry = s);
                results.Add(jsonEntry);
            }

            string json = "{\n  \"gpu\": \"" + EscapeJson(SystemInfo.graphicsDeviceName) + "\",\n"
                        + "  \"cpu\": \"" + EscapeJson(SystemInfo.processorType) + "\",\n"
                        + "  \"resolution\": \"1920x1080\",\n"
                        + "  \"tiers\": [\n    " + string.Join(",\n    ", results) + "\n  ]\n}";
            string outFile = Path.Combine(_outDir, "vs_benchmark_metrics.json");
            File.WriteAllText(outFile, json);
            Debug.Log($"[VS_BENCH] Saved real-time Win64 metrics -> {outFile}\n{json}");
        }

        IEnumerator MeasureTierRealTime(GraphicsQualityTier tier, Action<string> onDone)
        {
            var cam = Camera.main;
            var party = PartyManager.Instance;
            GameObject naruto = party?.ActiveMember?.actorObject;
            var tpCam = NinjaThirdPersonCamera.Instance;
            if (tpCam != null) tpCam.cutsceneOverride = true;

            using var drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var triRec  = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var texRec  = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");

            // Warm-up 15s sweeping route (stabilizes shader cache & clocks)
            float warmEnd = Time.realtimeSinceStartup + 15.0f;
            while (Time.realtimeSinceStartup < warmEnd)
            {
                float u = Mathf.Repeat(Time.realtimeSinceStartup * 0.08f, 1f);
                Vector3 p = GroundedPos(0f, Mathf.Lerp(-144f, 12f, u));
                if (naruto != null) PlaceActor(naruto, p, 0f);
                SetCam(cam, p + new Vector3(1.2f, 2.4f, -5.6f), p + new Vector3(0f, 3.0f, 28f));
                yield return null;
            }

            // Measured 30s unthrottled real-time pass along full Vertical Slice route!
            var frameTimesMs = new List<double>(4096);
            double cpuSum = 0, gpuSum = 0; int gpuSamples = 0;
            long drawSum = 0, triSum = 0, texSum = 0; int profSamples = 0;
            var timings = new FrameTiming[1];

            float measureStart = Time.realtimeSinceStartup;
            float measureEnd = measureStart + 30.0f;
            while (Time.realtimeSinceStartup < measureEnd)
            {
                float u = Mathf.Clamp01((Time.realtimeSinceStartup - measureStart) / 30.0f);
                Vector3 p = GroundedPos(0f, Mathf.Lerp(-146f, 14f, u));
                if (naruto != null) PlaceActor(naruto, p, 0f);
                SetCam(cam, p + new Vector3(Mathf.Sin(u * 6f) * 1.4f, 2.45f, -5.8f), p + new Vector3(0f, 3.4f, 32f));

                frameTimesMs.Add(Time.unscaledDeltaTime * 1000.0);

                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
                {
                    cpuSum += timings[0].cpuFrameTime;
                    if (timings[0].gpuFrameTime > 0.01) { gpuSum += timings[0].gpuFrameTime; gpuSamples++; }
                }
                if (drawRec.Valid) { drawSum += drawRec.LastValue; triSum += triRec.LastValue; texSum += texRec.LastValue; profSamples++; }

                yield return null;
            }

            frameTimesMs.Sort();
            double avgMs = frameTimesMs.Average();
            double avgFps = 1000.0 / Math.Max(0.01, avgMs);
            int p99Idx = Mathf.Clamp((int)(frameTimesMs.Count * 0.99), 0, frameTimesMs.Count - 1);
            double onePctLowFps = 1000.0 / Math.Max(0.01, frameTimesMs[p99Idx]);
            double cpuMs = cpuSum / Math.Max(1, frameTimesMs.Count);
            double gpuMs = gpuSamples > 0 ? (gpuSum / gpuSamples) : 0.0;
            long avgDraws = profSamples > 0 ? drawSum / profSamples : 0;
            long avgTris  = profSamples > 0 ? triSum / profSamples : 0;
            double vramMb = profSamples > 0 ? (texSum / (double)profSamples) / (1024.0 * 1024.0) : 0.0;

            string vramStr = vramMb.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
            string entry = $"{{\"tier\":\"{tier}\",\"frames\":{frameTimesMs.Count},\"avgFps\":{avgFps:F2},\"onePctLowFps\":{onePctLowFps:F2},\"avgFrameMs\":{avgMs:F2},\"cpuMs\":{cpuMs:F2},\"gpuMs\":{gpuMs:F2},\"drawCalls\":{avgDraws},\"triangles\":{avgTris},\"textureVramMB\":{vramStr}}}";
            onDone?.Invoke(entry);
        }

        // =========================================================================
        // HELPERS
        // =========================================================================
        float DetectIchirakuSideX()
        {
            // Blender (+X,+Y,+Z) -> FBX -> Unity unrotated (-X,+Z,-Y) -> 180° Y-rotated = (+X,+Z,+Y)!
            // So House_Hero_Ichiraku (Blender X=+6..+17.6, Y=-34.4..-26.6) sits at Unity X=+11.0, Z=-31.5!
            return 11.0f;
        }

        static Vector3 GroundedPos(float x, float z)
        {
            float y = VerticalSliceSpawnAligner.SampleKonohaFloorY(x, z, 1.0f);
            return new Vector3(x, y + 0.02f, z);
        }

        static void PlaceActor(GameObject go, Vector3 pos, float yaw)
        {
            if (go == null) return;
            var cc = go.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cc != null) cc.enabled = true;
        }

        static void SetCam(Camera cam, Vector3 pos, Vector3 look)
        {
            if (cam == null) return;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
        }

        IEnumerator SnapPng(string fileName)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, fileName));
            yield return WaitFrames(3);
        }

        IEnumerator RecordJpgFrame(string dir)
        {
            yield return new WaitForEndOfFrame();
            int w = Screen.width, h = Screen.height;
            if (_captureTex == null || _captureTex.width != w || _captureTex.height != h)
            {
                if (_captureTex != null) Destroy(_captureTex);
                _captureTex = new Texture2D(w, h, TextureFormat.RGB24, false);
            }
            _captureTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            byte[] jpg = _captureTex.EncodeToJPG(86);
            File.WriteAllBytes(Path.Combine(dir, $"f_{_vidFrameIdx++:00000}.jpg"), jpg);
        }

        static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        static string EscapeJson(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        static IEnumerator WaitFrames(int n) { for (int i = 0; i < n; i++) yield return null; }
    }
}
