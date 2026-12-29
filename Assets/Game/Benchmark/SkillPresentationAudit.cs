using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.Save;
using NarutoGame.UI;
using NarutoGame.VerticalSlice;
using UnityEngine;

namespace NarutoGame.Benchmark
{
    // Run the actual E and Q commands in either player with -skillqa -skillout <directory>.
    public sealed partial class SkillPresentationAudit : MonoBehaviour
    {
        string _dir;
        bool _video;
        bool _offscreen;
        bool _high, _super;
        int _errors;
        readonly List<string> _report = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-skillqa") < 0) return;
            int index = Array.IndexOf(args, "-skillout");
            string path = index >= 0 && index + 1 < args.Length ? args[index + 1] :
                Path.Combine(Application.temporaryCachePath, "SkillQA");
            Directory.CreateDirectory(path);
            GameSaveSystem.AuditSaveDirectory = Path.Combine(path, "TestSaves");
            var go = new GameObject("Skill audit");
            DontDestroyOnLoad(go);
            var audit = go.AddComponent<SkillPresentationAudit>();
            audit._dir = path;
            audit._video = Array.IndexOf(args, "-skillvideo") >= 0;
            audit._offscreen = Array.IndexOf(args, "-skillframes") >= 0;
            audit._super = Array.IndexOf(args, "-skillsuper") >= 0;
            audit._high = audit._super || Array.IndexOf(args, "-skillhigh") >= 0;
        }

        void OnEnable() => Application.logMessageReceived += ReadLog;
        void OnDisable() => Application.logMessageReceived -= ReadLog;
        void ReadLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) _errors++;
        }

        void Record(bool ok, string message)
        {
            if (!ok) _errors++;
            string line = (ok ? "[PASS] " : "[FAIL] ") + message;
            _report.Add(line);
            Debug.Log(line);
        }

        IEnumerator Start()
        {
            for (int i = 0; i < 12; i++) yield return null;
            bool world = MainMenuController.Instance != null;
            if (world) MainMenuController.Instance.StartNewGame();
            for (int i = 0; PartyManager.Instance == null && i < 900; i++) yield return null;
            for (int i = 0; i < 22; i++) yield return null;
            var party = PartyManager.Instance;
            var player = NinjaPlayerController.Instance;
            var combat = CombatController.Instance;
            var camera = Camera.main;
            if (party == null || player == null || combat == null || camera == null)
            {
                Debug.LogError("Missing gameplay scene");
                Application.Quit(1);
                yield break;
            }
            Record(party.members.Count == (world ? 4 : 1), "Heroes loaded = " + party.members.Count);
            GraphicsQualityManager.Instance?.ApplyTier(_high ? GraphicsQualityTier.High : GraphicsQualityTier.Medium);
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            Time.timeScale = 1f;
            Time.captureFramerate = 30;
            player.inputLocked = false;
            player.useVirtualInput = true;
            var follow = NinjaThirdPersonCamera.Instance;
            follow.cutsceneOverride = true;
            follow.menuPanoramaMode = false;
            if (VerticalSliceAnimeHUD.Instance != null) VerticalSliceAnimeHUD.Instance.hideHudForPortraitShot = true;
            foreach (var canvas in FindObjectsOfType<Canvas>()) canvas.enabled = false;
            if (!world && Array.IndexOf(Environment.GetCommandLineArgs(), "-duelframes") >= 0)
            {
                yield return CaptureDuel(player, combat, camera, party.ActiveMember);
                Application.Quit(_errors == 0 ? 0 : 1);
                yield break;
            }
            if (!world && Array.IndexOf(Environment.GetCommandLineArgs(), "-actionframes") >= 0)
            {
                yield return CaptureActions(player, combat, camera, party.ActiveMember);
                Application.Quit(_errors == 0 ? 0 : 1);
                yield break;
            }
            var shader = Resources.Load<Shader>("SkillInk");
            Record(shader != null && shader.isSupported, "Ribbon shader supported");
            if (_offscreen && !world)
            {
                var core = Resources.Load<Shader>("WindCore");
                Record(core != null && core.isSupported, "Wind core shader supported");
                var quality = GraphicsQualityManager.Instance;
                if (_super) quality.SetRenderScale(1.5f);
                var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                float expected = _super ? 1.5f : (_high ? 1f : .86f);
                Record(pipeline != null && Mathf.Approximately(pipeline.renderScale, expected) &&
                    pipeline.upscalingFilter == UnityEngine.Rendering.Universal.UpscalingFilterSelection.FSR,
                    $"URP scale={pipeline?.renderScale:F2} filter={pipeline?.upscalingFilter}");
                var streets = GameObject.Find("Konoha_VerticalSlice_World/VillageStreets");
                int decks = 0, rails = 0;
                if (streets != null)
                {
                    foreach (var box in streets.GetComponentsInChildren<BoxCollider>())
                    {
                        var ray = new Ray(box.bounds.center + Vector3.up * 2f, Vector3.down);
                        if (!box.Raycast(ray, out var hit, 3f) || hit.normal.y < .99f) continue;
                        if (box.name.StartsWith("Deck_")) decks++;
                        if (box.name.StartsWith("Rail_")) rails++;
                    }
                }
                Record(decks == 14 && rails == 14, $"Balcony hits decks={decks} rails={rails}");
                var pose = camera.transform;
                pose.position = new Vector3(9, 3, -101);
                pose.LookAt(new Vector3(25, 5, -94));
                Capture(camera, "Academy");
                pose.position = new Vector3(14, 1, -50);
                pose.LookAt(new Vector3(4, -1.3f, -46));
                Capture(camera, "River");
            }
            Vector3 start = new Vector3(0, 2, world ? -117 : -108);
            int frame = 0;
            for (int index = 0; index < party.members.Count; ++index)
            {
                if (party.activeIndex != index) party.SwitchToIndex(index);
                foreach (var member in party.members)
                {
                    if (member.companionAi != null) member.companionAi.enabled = false;
                    if (member != party.ActiveMember) member.actorObject.transform.position = start + Vector3.right * 14f;
                }
                var active = party.ActiveMember;
                var fx = active.signatureVfx;
                var actor = active.actorObject.transform;
                for (int slot = 0; slot < 2; ++slot)
                {
                    bool ultimate = slot == 1;
                    string name = active.characterId + (ultimate ? "_Q" : "_E");
                    party.ReviveAndRestoreAll();
                    bool leftHand = active.characterId == "Sasuke";
                    Quaternion heading = Quaternion.Euler(0, leftHand ? -106f : 106f, 0);
                    actor.rotation = heading;
                    player.TeleportTo(start + Vector3.forward * (ultimate ? 9f : 0f));
                    // Let the teleport landing finish so it cannot interrupt the cast.
                    for (int i = 0; i < 24 || (i < 90 && player.mode != NinjaLocomotionMode.Grounded); ++i) yield return null;
                    Vector3 root = actor.position;
                    bool fired = ultimate ? combat.ExecuteUltimateJutsu(party, active) : combat.ExecuteSignatureSkill(active);
                    bool blocked = ultimate ? !combat.ExecuteUltimateJutsu(party, active) : !combat.ExecuteSignatureSkill(active);
                    int castSerial = active.heroController.ActionSerial;
                    float cost = active.maxChakra - active.currentChakra;
                    float strike = ultimate ? (active.isHealer ? HeroSignatureVFX.HealTime : HeroSignatureVFX.SealTime)
                        : (active.isHealer ? HeroSignatureVFX.SlamTime : HeroSignatureVFX.ThrustTime);
                    int peak = 0;
                    float lowestAnkle = float.PositiveInfinity;
                    var animator = active.heroController.Animator;
                    Transform left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    Transform right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                    int impactFrame = Mathf.CeilToInt(strike * 30);
                    for (int f = 0; f < 56; ++f)
                    {
                        float u = f / 55f;
                        float az = ((ultimate ? 0.72f : 1.05f) + 0.38f * u) * (leftHand ? -1 : 1);
                        float dist = (ultimate ? 5.6f : 4.18f) + 0.62f * Mathf.SmoothStep(0, 1, (u - 0.2f) * 3f);
                        Vector3 focus = root + Vector3.up * 1.01f + heading * Vector3.forward * (ultimate ? 0.42f : 1.04f);
                        camera.transform.position = focus + heading * new Vector3(Mathf.Sin(az) * dist, ultimate ? 1.76f : 0.77f, Mathf.Cos(az) * dist);
                        camera.transform.LookAt(focus);
                        camera.fieldOfView = 46f;
                        yield return new WaitForEndOfFrame();
                        peak = Mathf.Max(peak, fx.StrokeVertices);
                        if (castSerial != active.heroController.ActionSerial)
                        {
                            castSerial = active.heroController.ActionSerial;
                            Debug.Log($"Skill QA {name} frame {f} changed to {active.heroController.currentAction}");
                        }
                        if (f <= impactFrame + 8)
                            lowestAnkle = Mathf.Min(lowestAnkle, Mathf.Min(left.position.y, right.position.y) - actor.position.y);
                        if (f == impactFrame - 2 || f == impactFrame + 5 || f == impactFrame + 12 || f == impactFrame + 19)
                        {
                            if (_offscreen) Capture(camera, $"{name}_{f:00}");
                            else ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"{name}_{f:00}.png"));
                        }
                        if (_video)
                        {
                            string label = $"frame_{frame++:0000}";
                            if (_offscreen) Capture(camera, label, 1280, 720);
                            else ScreenCapture.CaptureScreenshot(Path.Combine(_dir, label + ".png"));
                        }
                        yield return null;
                    }
                    bool ok = fired && blocked && lowestAnkle > 0.06f && Mathf.Abs(cost - (ultimate ? 85 : 40)) < 0.01f &&
                        peak > 100 && fx.PoseFrames >= impactFrame && !fx.Casting && fx.StrokeVertices == 0 &&
                        Mathf.Abs(fx.ImpactAge - strike) <= 0.04f;
                    Record(ok, $"{name} chakra={cost:F0} cooldown={blocked} poseFrames={fx.PoseFrames} vertices={peak} impact={fx.ImpactAge:F3}s minAnkle={lowestAnkle:F3}m clean={!fx.Casting && fx.StrokeVertices == 0}");
                }
            }
            var last = party.ActiveMember.signatureVfx;
            last.TriggerPrimarySkill();
            yield return null;
            last.TriggerSecondarySkill();
            for (int i = 0; i < 3; i++) yield return null;
            Time.timeScale = 0;
            int frozen = last.StrokeVertices;
            for (int i = 0; i < 4; i++) yield return null;
            Record(last.Casting && frozen > 0 && last.StrokeVertices == frozen, "Recast and pause");
            Time.timeScale = 1f;
            player.TeleportTo(start);
            yield return null;
            Record(!last.Casting && last.StrokeVertices == 0, "Clear on teleport");
            _report.Add("Errors = " + _errors);
            File.WriteAllLines(Path.Combine(_dir, "skills.txt"), _report);
            Application.Quit(_errors == 0 ? 0 : 1);
        }

        // Explicitly submit the camera in hidden players where the back buffer can be skipped.
        void Capture(Camera camera, string label, int width = 1920, int height = 1080)
        {
            var previous = RenderTexture.active;
            var destination = camera.targetTexture;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                File.WriteAllBytes(Path.Combine(_dir, label + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = destination;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
            }
        }
    }
}
