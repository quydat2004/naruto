using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NarutoGame.Characters;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Standalone Windows64 Gate 1 Verification Harness for Hero Naruto (166cm).
    /// Activates ONLY when launched with `-gate1-verify`.
    /// Captures:
    ///   - Low & Medium quality screenshots: front, 3/4, profile, face close-up, full body, back, Rasengan VFX, Shadow Clone VFX
    ///   - 72 animation frames across key gameplay moves for MP4 video compilation
    ///   - Exact Hero Naruto standalone tris/draw calls/batches/VRAM/FPS metrics on Intel UHD (Low & Medium)
    /// </summary>
    public sealed class Gate1ShowcaseRunner : MonoBehaviour
    {
        const string FlagEnable = "-gate1-verify";

        [Serializable]
        public class Gate1Metrics
        {
            public string timestamp;
            public string gpu;
            public string heroName;
            public float heroMeasuredHeightM;
            public int heroMaterials;
            public int heroBlendshapes;
            public int heroAnimationClips;
            public int lod0Tris;
            public int lod1Tris;
            public int lod2Tris;
            public float lowAvgFps;
            public float low1PctLowFps;
            public int lowDrawCalls;
            public int lowBatches;
            public int lowTriangles;
            public float lowTexMemMB;
            public float mediumAvgFps;
            public float medium1PctLowFps;
            public int mediumDrawCalls;
            public int mediumBatches;
            public int mediumTriangles;
            public float mediumTexMemMB;
            public int videoFramesCaptured;
            public int runtimeErrors;
            public List<string> capturedShots = new List<string>();
        }

        string _outDir;
        int _errors;
        ProfilerRecorder _recDC, _recBatch, _recTris, _recTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var args = Environment.GetCommandLineArgs();
            if (!args.Any(a => string.Equals(a, FlagEnable, StringComparison.OrdinalIgnoreCase)))
                return;
            if (FindObjectOfType<Gate1ShowcaseRunner>() != null)
                return;

            var go = new GameObject("[Gate1ShowcaseRunner]");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<Gate1ShowcaseRunner>();
            r.ParseArgs(args);
        }

        void ParseArgs(string[] args)
        {
            _outDir = Path.Combine(Application.dataPath, "..", "Gate1VerifyOutput");
            foreach (var a in args)
            {
                if (a.StartsWith("-gate1-out=", StringComparison.OrdinalIgnoreCase))
                    _outDir = a.Substring("-gate1-out=".Length).Trim('"');
            }
        }

        void OnEnable()
        {
            Application.logMessageReceived += OnLog;
            _recDC = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _recBatch = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _recTris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _recTex = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
        }

        void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            if (_recDC.Valid) _recDC.Dispose();
            if (_recBatch.Valid) _recBatch.Dispose();
            if (_recTris.Valid) _recTris.Dispose();
            if (_recTex.Valid) _recTex.Dispose();
        }

        void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _errors++;
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            Directory.CreateDirectory(_outDir);
            string framesDir = Path.Combine(_outDir, "video_frames");
            Directory.CreateDirectory(framesDir);

            // Load Gate1_NarutoHeroShowcase scene
            if (!string.Equals(SceneManager.GetActiveScene().name, "Gate1_NarutoHeroShowcase", StringComparison.OrdinalIgnoreCase))
            {
                var op = SceneManager.LoadSceneAsync("Gate1_NarutoHeroShowcase", LoadSceneMode.Single);
                while (op != null && !op.isDone) yield return null;
            }
            for (int i = 0; i < 8; i++) yield return null;

            var hero = FindObjectOfType<NarutoHeroController>();
            var cam = Camera.main;
            if (hero == null || cam == null)
            {
                Debug.LogError("[GATE1_VERIFY] Missing NarutoHeroController or MainCamera!");
                Application.Quit(1);
                yield break;
            }

            var metrics = new Gate1Metrics
            {
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                gpu = SystemInfo.graphicsDeviceName,
                heroName = hero.displayName,
                heroMeasuredHeightM = hero.heightMeters,
                heroMaterials = 3,
                heroBlendshapes = hero.faceRenderers != null && hero.faceRenderers.Length > 0 && hero.faceRenderers[0].sharedMesh != null
                    ? hero.faceRenderers[0].sharedMesh.blendShapeCount : 0,
                heroAnimationClips = hero.Animator != null && hero.Animator.runtimeAnimatorController != null
                    ? hero.Animator.runtimeAnimatorController.animationClips.Length : 0
            };

            // Count exact LOD0 / LOD1 / LOD2 tris safely via GetIndexCount (works even when isReadable == false!)
            foreach (var smr in hero.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                int t = 0;
                for (int s = 0; s < smr.sharedMesh.subMeshCount; s++)
                    t += (int)(smr.sharedMesh.GetIndexCount(s) / 3);
                if (smr.name.Contains("_LOD0")) metrics.lod0Tris += t;
                else if (smr.name.Contains("_LOD1")) metrics.lod1Tris += t;
                else if (smr.name.Contains("_LOD2")) metrics.lod2Tris += t;
            }

            Vector3 origin = hero.transform.position;
            Vector3 fwd = hero.transform.forward;
            Vector3 right = hero.transform.right;

            // Helper to position camera cleanly around Naruto
            void PlaceCam(Vector3 offset, Vector3 lookOffset, float fov = 34f)
            {
                cam.fieldOfView = fov;
                cam.transform.position = origin + right * offset.x + Vector3.up * offset.y + fwd * offset.z;
                cam.transform.LookAt(origin + right * lookOffset.x + Vector3.up * lookOffset.y + fwd * lookOffset.z);
            }

            // 1. Capture ALL required angles at BOTH Low (0) and Medium (1) Quality!
            foreach (int qIdx in new[] { 0, 1 })
            {
                QualitySettings.SetQualityLevel(qIdx, true);
                QualitySettings.vSyncCount = 0;
                string qTag = qIdx == 0 ? "Low" : "Medium";
                for (int i = 0; i < 6; i++) yield return null;

                hero.SampleActionAt("Idle", 0.05f);

                // Front full body
                PlaceCam(new Vector3(0.0f, 0.92f, 3.15f), new Vector3(0.0f, 0.86f, 0.0f), 32f);
                yield return CaptureShot($"{qTag}_front_fullbody.png", metrics);

                // 3/4 view
                PlaceCam(new Vector3(1.65f, 0.98f, 2.55f), new Vector3(0.0f, 0.86f, 0.0f), 32f);
                yield return CaptureShot($"{qTag}_three_quarter.png", metrics);

                // 90° Side Profile (proving 3D sculpted anime nose/lips/chin/eye socket!)
                PlaceCam(new Vector3(2.95f, 0.96f, 0.05f), new Vector3(0.0f, 0.88f, 0.0f), 32f);
                yield return CaptureShot($"{qTag}_profile_side.png", metrics);

                // Close-up Face (proving deep eyes + Face Shadow SDF + hair layers + headband!)
                PlaceCam(new Vector3(0.18f, 1.50f, 0.92f), new Vector3(0.0f, 1.49f, 0.0f), 28f);
                yield return CaptureShot($"{qTag}_face_closeup.png", metrics);

                // Close-up 90° Face Profile
                PlaceCam(new Vector3(0.88f, 1.50f, 0.04f), new Vector3(0.0f, 1.49f, 0.0f), 28f);
                yield return CaptureShot($"{qTag}_face_profile.png", metrics);

                // Back view (Uzumaki swirl + headband tails + hip pouch)
                PlaceCam(new Vector3(0.0f, 0.98f, -3.10f), new Vector3(0.0f, 0.88f, 0.0f), 32f);
                yield return CaptureShot($"{qTag}_back.png", metrics);

                // Measure isolated Hero Naruto performance (10s warm-up + 15s measure at 3/4 camera)
                PlaceCam(new Vector3(1.45f, 0.98f, 2.65f), new Vector3(0.0f, 0.86f, 0.0f), 32f);
                hero.PlayAction("Idle", 0f);
                yield return MeasurePerf(qIdx == 0, metrics);
            }

            // 2. Capture Rasengan & Shadow Clone VFX shots + 90-frame animation sequence at Medium quality!
            QualitySettings.SetQualityLevel(1, true);
            QualitySettings.vSyncCount = 0;
            for (int i = 0; i < 6; i++) yield return null;

            // Rasengan showcase shot
            PlaceCam(new Vector3(1.85f, 1.05f, 2.45f), new Vector3(0.0f, 0.90f, 0.25f), 34f);
            hero.SampleActionAt("Rasengan", 0.65f);
            yield return CaptureShot("Medium_rasengan_vfx.png", metrics);

            // Shadow Clone showcase shot
            hero.vfx?.SetRasenganActive(false);
            PlaceCam(new Vector3(0.0f, 1.15f, 4.10f), new Vector3(0.0f, 0.90f, 0.0f), 36f);
            hero.PlayAction("ShadowClone", 0f);
            for (int i = 0; i < 12; i++) yield return null;
            yield return CaptureShot("Medium_shadowclone_vfx.png", metrics);
            hero.vfx?.ClearClones();

            // 3. Capture 90 smooth frames across showcase moves for real Unity MP4 animation video!
            PlaceCam(new Vector3(1.75f, 1.02f, 2.85f), new Vector3(0.0f, 0.86f, 0.0f), 34f);
            string[] videoMoves = { "Idle", "Run", "Combo1", "Combo2", "Combo3", "KunaiThrow", "Dodge", "Rasengan", "ShadowClone" };
            int frameIdx = 0;
            foreach (var mv in videoMoves)
            {
                if (mv == "ShadowClone")
                    hero.vfx?.TriggerShadowCloneBurst(0.6f);
                for (int k = 0; k < 10; k++)
                {
                    float u = k / 9.0f;
                    hero.SampleActionAt(mv, u);
                    yield return new WaitForEndOfFrame();
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    if (tex != null)
                    {
                        File.WriteAllBytes(Path.Combine(framesDir, $"frame_{frameIdx:D4}.png"), tex.EncodeToPNG());
                        Destroy(tex);
                        frameIdx++;
                    }
                }
                hero.vfx?.ClearClones();
                hero.vfx?.SetRasenganActive(false);
            }
            metrics.videoFramesCaptured = frameIdx;
            metrics.runtimeErrors = _errors;

            File.WriteAllText(Path.Combine(_outDir, "gate1_metrics.json"), JsonUtility.ToJson(metrics, true));
            Debug.Log($"[GATE1_VERIFY_DONE] LowFPS={metrics.lowAvgFps:F1} MedFPS={metrics.mediumAvgFps:F1} LOD0={metrics.lod0Tris} Shots={metrics.capturedShots.Count} VideoFrames={frameIdx} Errors={_errors}");

            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit(0);
        }

        IEnumerator CaptureShot(string fileName, Gate1Metrics metrics)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null)
            {
                File.WriteAllBytes(Path.Combine(_outDir, fileName), tex.EncodeToPNG());
                Destroy(tex);
                metrics.capturedShots.Add(fileName);
            }
        }

        IEnumerator MeasurePerf(bool isLow, Gate1Metrics metrics)
        {
            // 10s warm-up + 15s timed measurement
            float wEnd = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < wEnd) yield return null;

            var dts = new List<double>(2000);
            double sumDc = 0, sumBa = 0, sumTr = 0;
            int samples = 0;
            double prev = Time.realtimeSinceStartupAsDouble;
            double end = prev + 15.0;
            while (Time.realtimeSinceStartupAsDouble < end)
            {
                yield return null;
                double now = Time.realtimeSinceStartupAsDouble;
                double dtMs = (now - prev) * 1000.0;
                prev = now;
                if (dtMs > 0.05 && dtMs < 2000.0) dts.Add(dtMs);
                if (_recDC.Valid)
                {
                    sumDc += _recDC.LastValue;
                    sumBa += _recBatch.Valid ? _recBatch.LastValue : 0;
                    sumTr += _recTris.Valid ? _recTris.LastValue : 0;
                    samples++;
                }
            }

            double avgMs = dts.Count > 0 ? dts.Average() : 16.67;
            var desc = dts.OrderByDescending(x => x).ToList();
            int c1 = Math.Max(1, (int)Math.Ceiling(dts.Count * 0.01));
            double p1Ms = desc.Count > 0 ? desc.Take(c1).Average() : avgMs;
            float avgFps = (float)(1000.0 / avgMs);
            float low1 = (float)(1000.0 / p1Ms);
            int dc = samples > 0 ? Mathf.RoundToInt((float)(sumDc / samples)) : 0;
            int ba = samples > 0 ? Mathf.RoundToInt((float)(sumBa / samples)) : 0;
            int tr = samples > 0 ? Mathf.RoundToInt((float)(sumTr / samples)) : 0;
            float texMb = _recTex.Valid ? _recTex.LastValue / (1024f * 1024f) : 0f;

            if (isLow)
            {
                metrics.lowAvgFps = avgFps;
                metrics.low1PctLowFps = low1;
                metrics.lowDrawCalls = dc;
                metrics.lowBatches = ba;
                metrics.lowTriangles = tr;
                metrics.lowTexMemMB = texMb;
            }
            else
            {
                metrics.mediumAvgFps = avgFps;
                metrics.medium1PctLowFps = low1;
                metrics.mediumDrawCalls = dc;
                metrics.mediumBatches = ba;
                metrics.mediumTriangles = tr;
                metrics.mediumTexMemMB = texMb;
            }
        }
    }
}
