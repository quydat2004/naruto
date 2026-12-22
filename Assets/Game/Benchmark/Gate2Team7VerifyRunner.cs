using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NarutoGame.Characters;
using NarutoGame.Core;
using NarutoGame.Party;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Automated Gate 2 Windows64 standalone verifier (-gate2verify).
    /// Validates:
    ///  1. Team 7 hero proportions (Kakashi 181, Sasuke 168, Naruto 166, Sakura 161cm), materials, tris, clips
    ///  2. Signature VFX (Chidori, Cherry Blossom Impact, Mystical Palm Heal, Raikiri, Kamui)
    ///  3. 4-member Party switching (0..3), Companion AI wedge follow, Sakura automatic healer AI
    ///  4. All 49 characters registered in CharacterRosterDatabase
    ///  5. Standalone Win64 FPS / DrawCalls / Tris / VRAM in Low & Medium quality + 0 runtime errors
    /// </summary>
    public sealed class Gate2Team7VerifyRunner : MonoBehaviour
    {
        static bool _bootstrapped;
        string _outDir;
        readonly List<string> _runtimeErrors = new List<string>();
        readonly List<string> _runtimeWarnings = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_bootstrapped) return;
            var args = Environment.GetCommandLineArgs();
            bool enabled = false;
            string outDir = Path.Combine(Application.persistentDataPath, "Gate2Verify");
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-gate2verify", StringComparison.OrdinalIgnoreCase))
                    enabled = true;
                else if (string.Equals(args[i], "-gate2out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    outDir = args[i + 1];
            }
            if (!enabled) return;
            _bootstrapped = true;

            var go = new GameObject("Gate2Team7VerifyRunner");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<Gate2Team7VerifyRunner>();
            runner._outDir = outDir;
        }

        void OnEnable()  { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _runtimeErrors.Add($"{type}: {msg}");
            else if (type == LogType.Warning)
                _runtimeWarnings.Add(msg);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_outDir);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            var party = FindObjectOfType<PartyManager>();
            // Immediately hold Companion AI in clean front-facing showcase formation before measuring/capturing portraits!
            if (party != null)
            {
                float[] xs = { -1.65f, -0.55f, 0.55f, 1.65f };
                for (int i = 0; i < party.members.Count; i++)
                {
                    var m = party.members[i];
                    if (m.companionAi != null) m.companionAi.enabled = false;
                    if (m.actorObject != null && i < xs.Length)
                    {
                        m.actorObject.transform.position = new Vector3(xs[i], 0.145f, 26.0f);
                        m.actorObject.transform.rotation = Quaternion.identity;
                        m.heroController?.PlayAction("Idle", 0f);
                    }
                }
            }
            yield return WaitFrames(8);
            var cam = Camera.main;
            var roster = Resources.Load<CharacterRosterDatabase>("CharacterRosterDatabase");

            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"gpu\": \"{Escape(SystemInfo.graphicsDeviceName)}\",");
            sb.AppendLine($"  \"resolution\": \"{Screen.width}x{Screen.height}\",");
            sb.AppendLine($"  \"rosterCount\": {(roster != null && roster.entries != null ? roster.entries.Count : 0)},");

            // Measure each Team 7 hero metrics (height, tris, materials, clips)
            sb.AppendLine("  \"team7Metrics\": [");
            if (party != null)
            {
                for (int i = 0; i < party.members.Count; i++)
                {
                    var m = party.members[i];
                    var go = m.actorObject;
                    int lod0Tris = 0;
                    var mats = new HashSet<Material>();
                    Bounds b = new Bounds(go.transform.position, Vector3.zero);
                    bool firstB = true;
                    foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (smr.name.EndsWith("_LOD0", StringComparison.OrdinalIgnoreCase) && smr.sharedMesh != null)
                        {
                            for (int s = 0; s < smr.sharedMesh.subMeshCount; s++)
                                lod0Tris += (int)(smr.sharedMesh.GetIndexCount(s) / 3);
                            if (firstB) { b = smr.bounds; firstB = false; }
                            else b.Encapsulate(smr.bounds);
                        }
                        if (smr.sharedMaterial != null) mats.Add(smr.sharedMaterial);
                    }
                    var anim = go.GetComponent<Animator>();
                    int clipCount = anim != null && anim.runtimeAnimatorController != null
                        ? anim.runtimeAnimatorController.animationClips.Length : 0;

                    string comma = (i + 1 < party.members.Count) ? "," : "";
                    sb.AppendLine($"    {{ \"id\": \"{Escape(m.characterId)}\", \"heightM\": {b.size.y:F3}, \"lod0Tris\": {lod0Tris}, \"materials\": {mats.Count}, \"clips\": {clipCount} }}{comma}");
                }
            }
            sb.AppendLine("  ],");

            // 1. Capture Low quality lineup (all 4 Team 7 heroes showing exact relative heights)
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Low);
            yield return WaitFrames(10);

            // Re-affirm showcase alignment after switching quality
            if (party != null)
            {
                float[] xs = { -1.65f, -0.55f, 0.55f, 1.65f };
                for (int i = 0; i < party.members.Count; i++)
                {
                    var m = party.members[i];
                    if (m.companionAi != null) m.companionAi.enabled = false;
                    if (m.actorObject != null && i < xs.Length)
                    {
                        m.actorObject.transform.position = new Vector3(xs[i], 0.145f, 26.0f);
                        m.actorObject.transform.rotation = Quaternion.identity;
                        m.heroController?.PlayAction("Idle", 0f);
                    }
                }
            }

            if (cam != null)
            {
                // Full Team 7 lineup (Low)
                cam.transform.position = new Vector3(0.0f, 1.18f, 30.8f);
                cam.transform.LookAt(new Vector3(0.0f, 0.96f, 26.0f));
                yield return WaitFrames(5);
                yield return Capture("01_team7_lineup_low.png");

                // Measure Low performance (8s steady window)
                var lowPerf = new PerfSample();
                yield return MeasurePerf(6.0f, lowPerf);

                // Switch to Medium quality (MSAA 2x)
                GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Medium);
                yield return WaitFrames(8);
                yield return Capture("02_team7_lineup_medium.png");

                var medPerf = new PerfSample();
                yield return MeasurePerf(6.0f, medPerf);

                // Close-up portraits of Sasuke (x=-0.55), Sakura (x=+0.55), Kakashi (x=+1.65)
                if (party != null && party.members.Count >= 4)
                {
                    Vector3 sasPos = party.members[1].actorObject.transform.position;
                    cam.transform.position = sasPos + new Vector3(0.45f, 1.48f, 1.55f);
                    cam.transform.LookAt(sasPos + new Vector3(0f, 1.40f, 0f));
                    yield return WaitFrames(4);
                    yield return Capture("03_sasuke_closeup.png");

                    Vector3 sakPos = party.members[2].actorObject.transform.position;
                    cam.transform.position = sakPos + new Vector3(-0.42f, 1.42f, 1.50f);
                    cam.transform.LookAt(sakPos + new Vector3(0f, 1.35f, 0f));
                    yield return WaitFrames(4);
                    yield return Capture("04_sakura_closeup.png");

                    Vector3 kakPos = party.members[3].actorObject.transform.position;
                    cam.transform.position = kakPos + new Vector3(-0.48f, 1.58f, 1.65f);
                    cam.transform.LookAt(kakPos + new Vector3(0f, 1.52f, 0f));
                    yield return WaitFrames(4);
                    yield return Capture("05_kakashi_closeup.png");

                    // Action Showcase: Signature VFX for Team 7 (peak pose)!
                    cam.transform.position = new Vector3(0.0f, 1.55f, 31.2f);
                    cam.transform.LookAt(new Vector3(0.0f, 1.00f, 26.0f));
                    party.members[0].heroController?.SampleActionAt("Rasengan", 0.52f);
                    party.members[0].signatureVfx?.TriggerPrimarySkill();
                    party.members[1].heroController?.SampleActionAt("Rasengan", 0.52f);
                    party.members[1].signatureVfx?.TriggerPrimarySkill(); // Chidori
                    party.members[2].heroController?.SampleActionAt("Combo3", 0.55f);
                    party.members[2].signatureVfx?.TriggerPrimarySkill(); // Cherry Blossom Impact
                    party.members[3].heroController?.SampleActionAt("Rasengan", 0.52f);
                    party.members[3].signatureVfx?.TriggerPrimarySkill(); // Raikiri
                    yield return WaitFrames(8);
                    yield return Capture("06_team7_signature_vfx.png");

                    // Secondary Showcase: Heal Aura + Kamui Vortex
                    party.members[2].signatureVfx?.TriggerSecondarySkill(); // Mystical Palm Heal
                    party.members[3].signatureVfx?.TriggerSecondarySkill(); // Kamui Vortex
                    yield return WaitFrames(14);
                    yield return Capture("07_sakura_heal_kakashi_kamui.png");
                }

                // 2. Functional Test: Party Switch (0->1->2->3->0), Companion Follow AI & Sakura Auto-Heal AI
                bool switchOk = false;
                bool aiFollowOk = false;
                bool aiHealOk = false;

                if (party != null && party.members.Count >= 4)
                {
                    // Switch across all 4 slots
                    switchOk = party.SwitchToIndex(1) && party.SwitchToIndex(2) && party.SwitchToIndex(3) && party.SwitchToIndex(0);

                    // Move active leader (Naruto) 7m forward & let Companion AI follow for 2.2s
                    Vector3 narutoStart = party.members[0].actorObject.transform.position;
                    Vector3 sasukeStart = party.members[1].actorObject.transform.position;
                    party.members[0].actorObject.transform.position = narutoStart + new Vector3(0f, 0f, -7.0f);
                    // Damage Naruto to 40% HP so Sakura's healer AI triggers automatically!
                    party.members[0].currentHp = party.members[0].maxHp * 0.40f;
                    float hpBeforeHeal = party.members[0].currentHp;

                    float waitT = 0f;
                    while (waitT < 2.2f)
                    {
                        waitT += Time.deltaTime;
                        yield return null;
                    }

                    float sasukeMoved = Vector3.Distance(sasukeStart, party.members[1].actorObject.transform.position);
                    aiFollowOk = sasukeMoved > 1.5f;
                    aiHealOk = party.members[0].currentHp > hpBeforeHeal + 50f;

                    cam.transform.position = party.members[0].actorObject.transform.position + new Vector3(3.2f, 2.2f, 5.2f);
                    cam.transform.LookAt(party.members[0].actorObject.transform.position + Vector3.up * 0.9f);
                    yield return WaitFrames(4);
                    yield return Capture("08_party_ai_follow_and_heal.png");
                }

                sb.AppendLine($"  \"perfLow\": {{ \"avgFps\": {lowPerf.avgFps:F2}, \"onePctLow\": {lowPerf.onePctLow:F2}, \"drawCalls\": {lowPerf.drawCalls}, \"tris\": {lowPerf.tris}, \"texVramMb\": {lowPerf.texVramMb:F1} }},");
                sb.AppendLine($"  \"perfMedium\": {{ \"avgFps\": {medPerf.avgFps:F2}, \"onePctLow\": {medPerf.onePctLow:F2}, \"drawCalls\": {medPerf.drawCalls}, \"tris\": {medPerf.tris}, \"texVramMb\": {medPerf.texVramMb:F1} }},");
                sb.AppendLine($"  \"partySwitchPassed\": {(switchOk ? "true" : "false")},");
                sb.AppendLine($"  \"companionFollowPassed\": {(aiFollowOk ? "true" : "false")},");
                sb.AppendLine($"  \"sakuraAutoHealPassed\": {(aiHealOk ? "true" : "false")},");
            }

            sb.AppendLine($"  \"errorCount\": {_runtimeErrors.Count},");
            sb.AppendLine($"  \"warningCount\": {_runtimeWarnings.Count},");
            sb.AppendLine("  \"errors\": [");
            for (int i = 0; i < _runtimeErrors.Count; i++)
                sb.AppendLine($"    \"{Escape(_runtimeErrors[i])}\"{(i + 1 < _runtimeErrors.Count ? "," : "")}");
            sb.AppendLine("  ]");
            sb.AppendLine("}");

            File.WriteAllText(Path.Combine(_outDir, "gate2_verify_report.json"), sb.ToString());
            Debug.Log($"[GATE2_VERIFY] Report written to {_outDir}/gate2_verify_report.json (errors={_runtimeErrors.Count})");
            yield return WaitFrames(3);
            Application.Quit(0);
        }

        class PerfSample
        {
            public float avgFps;
            public float onePctLow;
            public long drawCalls;
            public long tris;
            public float texVramMb;
        }

        IEnumerator MeasurePerf(float seconds, PerfSample dst)
        {
            var dts = new List<float>(1024);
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
                float sum = 0f;
                for (int i = 0; i < dts.Count; i++) sum += dts[i];
                dst.avgFps = dts.Count / Mathf.Max(0.0001f, sum);
                dts.Sort();
                int idx99 = Mathf.Clamp((int)(dts.Count * 0.99f), 0, dts.Count - 1);
                dst.onePctLow = 1f / Mathf.Max(0.0001f, dts[idx99]);
            }
            dst.drawCalls = drawRec.Valid ? drawRec.LastValue : 0;
            dst.tris      = triRec.Valid ? triRec.LastValue : 0;
            dst.texVramMb = texRec.Valid ? (texRec.LastValue / (1024f * 1024f)) : 0f;
        }

        IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_outDir, fileName);
            ScreenCapture.CaptureScreenshot(path);
            yield return WaitFrames(3);
        }

        static IEnumerator WaitFrames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static string Escape(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", " ");
        }
    }
}
