using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NarutoGame.Audio;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Enemies;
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
            if (!world && Array.IndexOf(Environment.GetCommandLineArgs(), "-counterqa") >= 0)
            {
                yield return CheckCounters(player, party, camera);
                Application.Quit(_errors == 0 ? 0 : 1);
                yield break;
            }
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
            var bank = GameAudioManager.Instance;
            Record(bank && !bank.transform.Find("MusicSource") && bank.transform.Find("SkillSounds") &&
                !Resources.Load<AudioClip>("Audio/BGM_KonohaPeace") && !Resources.Load<AudioClip>("Audio/BGM_BossBattle"),
                "Skill channel present, no background music source or tracks");
            if (bank)
            {
                var seen = new HashSet<AudioClip>();
                foreach (HeroSignatureType hero in Enum.GetValues(typeof(HeroSignatureType)))
                {
                    var e = bank.SignatureSound(hero,false);
                    var q = bank.SignatureSound(hero,true);
                    Record(e && q && seen.Add(e) && seen.Add(q) && e.length > .15f && q.length > .15f,
                        $"{hero} audio E={e?.name}, Q={q?.name}");
                }
                var roster = Resources.Load<CharacterRosterDatabase>("CharacterRosterDatabase");
                Record(roster && roster.entries.TrueForAll(entry =>
                {
                    var sounds = bank.CounterSounds(CounterTechnique.Find(entry.characterId));
                    return sounds.flight && sounds.contact && sounds.flight != sounds.contact;
                }), "All sparring techniques have separate flight and contact audio");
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
                    int soundCount = bank.Releases;
                    bool charged = false;
                    int releases = 0;
                    void Released(string id) => releases++;
                    combat.OnSkillUsed += Released;
                    bool fired = ultimate ? combat.ExecuteUltimateJutsu(party, active) : combat.ExecuteSignatureSkill(active);
                    bool blocked = ultimate ? !combat.ExecuteUltimateJutsu(party, active) : !combat.ExecuteSignatureSkill(active);
                    int castSerial = active.heroController.ActionSerial;
                    float cost = active.maxChakra - active.currentChakra;
                    float strike = ultimate ? (active.isHealer ? HeroSignatureVFX.HealTime : HeroSignatureVFX.SealTime)
                        : (active.isHealer ? HeroSignatureVFX.SlamTime : HeroSignatureVFX.ThrustTime);
                    int peak = 0;
                    float peakLight = 0, peakWave = 0, waveRadius = 0;
                    float lowestAnkle = float.PositiveInfinity;
                    var animator = active.heroController.Animator;
                    var leftHandBone = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    var rightHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    int held = 0;
                    bool early = false;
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
                        if (f < impactFrame)
                        {
                            early |= releases != 0 || fx.ImpactAge >= 0 || bank.Releases != soundCount;
                            charged |= bank.Charging;
                            if (Vector3.Distance(leftHandBone.position, rightHandBone.position) < .2f) held++;
                        }
                        if (_offscreen && (f == 6 || f == 12))
                            Capture(camera, $"{name}_Seal_{f}", portrait: fx);
                        peak = Mathf.Max(peak, fx.StrokeVertices);
                        peakLight = Mathf.Max(peakLight, Shader.GetGlobalVector("_CastLight").w);
                        Vector4 wave = Shader.GetGlobalVector("_CastWave");
                        peakWave = Mathf.Max(peakWave,wave.w);
                        waveRadius = Mathf.Max(waveRadius,wave.z);
                        if (fx.ImpactAge < 0 && wave.w > .001f) early = true;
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
                        if (_offscreen && f == impactFrame + 8)
                        {
                            camera.transform.position = actor.position + heading * new Vector3(4, ultimate ? 7 : 4.6f, ultimate ? -9 : -6);
                            camera.transform.LookAt(actor.position + actor.forward * HeroSignatureVFX.ImpactOffset + Vector3.up*.42f);
                            Capture(camera, name + "_Wide");
                            camera.transform.position = focus + heading * new Vector3(Mathf.Sin(az) * dist, ultimate ? 1.76f : 0.77f, Mathf.Cos(az) * dist);
                            camera.transform.LookAt(focus);
                        }
                        if (_video)
                        {
                            string label = $"frame_{frame++:0000}";
                            if (_offscreen) Capture(camera, label, 1280, 720, fx);
                            else ScreenCapture.CaptureScreenshot(Path.Combine(_dir, label + ".png"));
                        }
                        yield return null;
                    }
                    combat.OnSkillUsed -= Released;
                    Record(charged == (!ultimate && !active.isHealer) && bank.Releases == soundCount + 1 && !bank.Charging,
                        $"{name} timed charge={charged} and one release sound");
                    Record(!early && releases == 1 && held >= 4, $"{name} seal frames={held}, early={early}, releases={releases}");
                    bool ok = fired && blocked && lowestAnkle > 0.06f && Mathf.Abs(cost - (ultimate ? 85 : 40)) < 0.01f &&
                        peak > 100 && fx.PoseFrames >= impactFrame && !fx.Casting && fx.StrokeVertices == 0 &&
                        Mathf.Abs(fx.ImpactAge - strike) <= 0.04f;
                    Record(ok, $"{name} chakra={cost:F0} cooldown={blocked} poseFrames={fx.PoseFrames} vertices={peak} impact={fx.ImpactAge:F3}s minAnkle={lowestAnkle:F3}m clean={!fx.Casting && fx.StrokeVertices == 0}");
                    Record(peakLight > .9f && Shader.GetGlobalVector("_CastLight").w == 0,
                        $"{name} cast lighting peaked at {peakLight:F2} and cleared");
                    Record(peakWave > .96f && Mathf.Abs(waveRadius-fx.ImpactRadius) < .01f &&
                        Shader.GetGlobalVector("_CastWave") == Vector4.zero,
                        $"{name} wave reached {waveRadius:F2} m and cleared");
                    if (!world && ultimate)
                    {
                        var clones = FindObjectsOfType<ShadowCloneTacticalAI>();
                        bool marked = clones.Length == 3;
                        var block = new MaterialPropertyBlock();
                        foreach (var clone in clones)
                        {
                            clone.GetComponentInChildren<SkinnedMeshRenderer>().GetPropertyBlock(block);
                            marked &= block.GetVector("_CloneWave").w == 1;
                        }
                        Record(marked, $"Summon wave on {clones.Length} clones");
                        if (marked) yield return CheckCloneStrike(clones);
                    }
                }
            }
            var last = party.ActiveMember.signatureVfx;
            party.ActiveMember.heroController.vfx?.ClearClones();
            int beforeCancel = bank.Releases;
            bool leaked = false;
            last.Cast(true, () => leaked = true);
            yield return new WaitForSeconds(.15f);
            party.ActiveMember.heroController.PlayAction("Hit");
            yield return new WaitForSeconds(HeroSignatureVFX.SealTime);
            Record(bank.Releases == beforeCancel && !bank.Charging && !leaked && !last.Casting && last.ImpactAge < 0 && last.StrokeVertices == 0 &&
                FindObjectsOfType<ShadowCloneTacticalAI>().Length == 0, "Interrupted seal cancels release and summon");
            party.ActiveMember.heroController.PlayAction("Idle", 0);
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
            Record(!last.Casting && last.StrokeVertices == 0 && Shader.GetGlobalVector("_CastLight").w == 0 &&
                Shader.GetGlobalVector("_CastWave") == Vector4.zero,
                "Clear strokes and cast lighting on teleport");
            _report.Add("Errors = " + _errors);
            File.WriteAllLines(Path.Combine(_dir, "skills.txt"), _report);
            Application.Quit(_errors == 0 ? 0 : 1);
        }

        // Bring a real target into reach after the summoning burst has expired.
        // The target must take no damage until a combo reaches its contact pose.
        IEnumerator CheckCloneStrike(ShadowCloneTacticalAI[] clones)
        {
            var rival = FindObjectOfType<EnemyAIController>();
            if (!rival) { Record(false, "Missing clone training target"); yield break; }
            rival.detectRange = rival.moveSpeed = rival.attackRange = 0f;
            var root = clones[0].transform;
            rival.transform.position = root.position + root.forward * 1.28f;
            var actors = Array.ConvertAll(clones, clone => clone.GetComponent<NarutoHeroController>());
            float hp = rival.CurrentHp;
            float firstContact = float.PositiveInfinity;
            var end = new WaitForEndOfFrame();
            bool traced = false;
            for (int f=0; f<48; ++f)
            {
                yield return end;
                foreach (var actor in actors)
                {
                    if (!actor || !actor.currentAction.StartsWith("Combo")) continue;
                    int step = actor.currentAction == "Combo1" ? 1 : actor.currentAction == "Combo2" ? 2 : 3;
                    // LateUpdate has already incremented actionElapsed on the first frame.
                    firstContact = Mathf.Min(firstContact, Time.time + NarutoGame.Animation.ActionMotion.Contact(step));
                    traced |= actor.Motion && actor.Motion.TrailVertices > 0;
                }
                if (rival.CurrentHp < hp)
                {
                    if (_offscreen) Capture(Camera.main, "CloneContact");
                    break;
                }
                yield return null;
            }
            float lag = Time.time - firstContact;
            Record(traced && rival.CurrentHp < hp && lag >= -.001f && lag < .04f,
                $"Clone contact offset={lag:F3}s damage={hp-rival.CurrentHp:F0} trail={traced}");
        }

        // Explicitly submit the camera in hidden players where the back buffer can be skipped.
        void Capture(Camera camera, string label, int width = 1920, int height = 1080, HeroSignatureVFX portrait = null)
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
                if (portrait)
                {
                    GL.PushMatrix();
                    GL.LoadPixelMatrix(0, width, height, 0);
                    bool shown = portrait.DrawPortrait(width, height);
                    GL.PopMatrix();
                    if (label.Contains("_Seal_")) Record(shown, label + " live portrait");
                }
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
