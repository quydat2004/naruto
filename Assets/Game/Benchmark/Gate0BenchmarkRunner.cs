using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using LeafVillage;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Automated Windows64 Standalone Benchmark & Ablation Harness for Gate 0.
    /// Inactive during normal gameplay; activates ONLY when launched with `-gate0-bench`.
    /// </summary>
    public sealed class Gate0BenchmarkRunner : MonoBehaviour
    {
        const string FlagEnable = "-gate0-bench";

        [Serializable]
        public class MeshEntry
        {
            public int rank;
            public string meshName;
            public string objectPath;
            public string rendererType;
            public int triangles;
            public int vertices;
            public int subMeshCount;
            public string materialName;
            public string shaderName;
            public string shadowCastingMode;
            public bool activeInHierarchy;
            public bool rendererEnabled;
            public bool isVisible;
            public int passCount;
        }

        [Serializable]
        public class BenchmarkCaseResult
        {
            public string caseName;
            public string sceneName;
            public string qualityLevelName;
            public int qualityLevelIndex;
            public string pipelineName;
            public int screenWidth;
            public int screenHeight;
            public float renderScale;
            public int msaaSamples;
            public float shadowDistance;
            public int shadowCascadeCount;
            public int shadowMapResolution;
            public bool softShadows;
            public bool depthTextureEnabled;
            public int vSyncCount;
            public float warmUpSeconds;
            public float measureSecondsRequested;
            public float measureSecondsActual;
            public int framesMeasured;
            public float avgFps;
            public float onePercentLowFps;
            public float pointOnePercentLowFps;
            public float minFps;
            public float maxFps;
            public float avgFrameMs;
            public float p99FrameMs;
            public float avgCpuFrameMs;
            public float avgCpuMainThreadMs;
            public float avgCpuRenderThreadMs;
            public float avgGpuFrameMs;
            public int gpuTimingValidSamples;
            public int avgDrawCalls;
            public int avgBatches;
            public int avgSetPassCalls;
            public int avgTriangles;
            public int avgVertices;
            public float textureMemoryMB;
            public float meshMemoryMB;
            public float totalUsedMemoryMB;
            public float gfxDriverMemoryMB;
            public string screenshotFile;
            public int runtimeErrors;
            public int runtimeWarnings;
            public string notes;
        }

        [Serializable]
        public class SceneMeshAudit
        {
            public string sceneName;
            public int totalRenderers;
            public int activeRenderers;
            public long totalSceneTriangles;
            public long activeSceneTriangles;
            public int twoSidedShadowRenderers;
            public List<MeshEntry> top20Meshes = new List<MeshEntry>();
        }

        [Serializable]
        public class BenchmarkReport
        {
            public string runId;
            public string mode;
            public string timestamp;
            public bool isDevelopmentBuild;
            public string unityVersion;
            public string os;
            public string cpu;
            public int cpuCores;
            public int systemMemoryMB;
            public string gpu;
            public string graphicsApi;
            public int gpuMemoryMB;
            public int targetWidth;
            public int targetHeight;
            public List<SceneMeshAudit> meshAudits = new List<SceneMeshAudit>();
            public List<BenchmarkCaseResult> results = new List<BenchmarkCaseResult>();
            public List<string> errors = new List<string>();
        }

        string _mode = "baseline";
        string _outDir;
        float _warmUpSec = 30f;
        float _measureSec = 60f;
        float _ablationWarmUpSec = 10f;
        float _ablationMeasureSec = 15f;
        int _targetWidth = 1920;
        int _targetHeight = 1080;
        bool _fullscreen = false;
        string _presetsCsv = "0,1,2";
        string _scenesCsv = "Konoha_Naruto,Team7";
        bool _includeLowNativeScale = false;

        readonly List<string> _errorLogs = new List<string>();
        int _caseErrors;
        int _caseWarnings;

        ProfilerRecorder _recDrawCalls;
        ProfilerRecorder _recBatches;
        ProfilerRecorder _recSetPass;
        ProfilerRecorder _recTris;
        ProfilerRecorder _recVerts;
        ProfilerRecorder _recTexMem;
        ProfilerRecorder _recMeshMem;
        ProfilerRecorder _recTotalMem;
        ProfilerRecorder _recGfxMem;

        readonly FrameTiming[] _frameTimings = new FrameTiming[4];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var args = Environment.GetCommandLineArgs();
            if (!args.Any(a => string.Equals(a, FlagEnable, StringComparison.OrdinalIgnoreCase)))
                return;

            if (FindObjectOfType<Gate0BenchmarkRunner>() != null)
                return;

            var go = new GameObject("[Gate0BenchmarkRunner]");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<Gate0BenchmarkRunner>();
            runner.ParseArgs(args);
        }

        void ParseArgs(string[] args)
        {
            _outDir = Path.Combine(Application.dataPath, "..", "BenchmarkOutput");
            foreach (var raw in args)
            {
                if (TryGetArg(raw, "-bench-mode=", out var mode)) _mode = mode.ToLowerInvariant();
                else if (TryGetArg(raw, "-bench-out=", out var outDir)) _outDir = outDir;
                else if (TryGetArg(raw, "-bench-warmup=", out var w) && float.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out var wf)) _warmUpSec = wf;
                else if (TryGetArg(raw, "-bench-measure=", out var m) && float.TryParse(m, NumberStyles.Float, CultureInfo.InvariantCulture, out var mf)) _measureSec = mf;
                else if (TryGetArg(raw, "-bench-ablation-warmup=", out var aw) && float.TryParse(aw, NumberStyles.Float, CultureInfo.InvariantCulture, out var awf)) _ablationWarmUpSec = awf;
                else if (TryGetArg(raw, "-bench-ablation-measure=", out var am) && float.TryParse(am, NumberStyles.Float, CultureInfo.InvariantCulture, out var amf)) _ablationMeasureSec = amf;
                else if (TryGetArg(raw, "-bench-width=", out var sw) && int.TryParse(sw, out var swi)) _targetWidth = swi;
                else if (TryGetArg(raw, "-bench-height=", out var sh) && int.TryParse(sh, out var shi)) _targetHeight = shi;
                else if (TryGetArg(raw, "-bench-fullscreen=", out var fs)) _fullscreen = fs == "1" || fs.Equals("true", StringComparison.OrdinalIgnoreCase);
                else if (TryGetArg(raw, "-bench-presets=", out var pr)) _presetsCsv = pr;
                else if (TryGetArg(raw, "-bench-scenes=", out var sc)) _scenesCsv = sc;
                else if (TryGetArg(raw, "-bench-low-native=", out var ln)) _includeLowNativeScale = ln == "1" || ln.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
        }

        static bool TryGetArg(string raw, string prefix, out string value)
        {
            if (raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                value = raw.Substring(prefix.Length).Trim('"');
                return true;
            }
            value = null;
            return false;
        }

        void OnEnable()
        {
            Application.logMessageReceived += OnLog;
            StartRecorders();
        }

        void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            StopRecorders();
        }

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _caseErrors++;
                if (_errorLogs.Count < 100)
                    _errorLogs.Add($"[{type}] {condition}");
            }
            else if (type == LogType.Warning)
            {
                _caseWarnings++;
            }
        }

        void StartRecorders()
        {
            StopRecorders();
            _recDrawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _recBatches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _recSetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _recTris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _recVerts = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            _recTexMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            _recMeshMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Mesh Memory");
            _recTotalMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _recGfxMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
        }

        void StopRecorders()
        {
            DisposeRec(ref _recDrawCalls);
            DisposeRec(ref _recBatches);
            DisposeRec(ref _recSetPass);
            DisposeRec(ref _recTris);
            DisposeRec(ref _recVerts);
            DisposeRec(ref _recTexMem);
            DisposeRec(ref _recMeshMem);
            DisposeRec(ref _recTotalMem);
            DisposeRec(ref _recGfxMem);
        }

        static void DisposeRec(ref ProfilerRecorder r)
        {
            if (r.Valid) r.Dispose();
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            Screen.SetResolution(_targetWidth, _targetHeight, _fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            Directory.CreateDirectory(_outDir);

            // Allow display mode & first scene initialization to settle
            for (int i = 0; i < 10; i++) yield return null;

            var report = new BenchmarkReport
            {
                runId = $"{_mode}_{DateTime.Now:yyyyMMdd_HHmmss}",
                mode = _mode,
                timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                isDevelopmentBuild = Debug.isDebugBuild,
                unityVersion = Application.unityVersion,
                os = SystemInfo.operatingSystem,
                cpu = SystemInfo.processorType,
                cpuCores = SystemInfo.processorCount,
                systemMemoryMB = SystemInfo.systemMemorySize,
                gpu = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                gpuMemoryMB = SystemInfo.graphicsMemorySize,
                targetWidth = _targetWidth,
                targetHeight = _targetHeight
            };

            var sceneList = _scenesCsv.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                      .Select(s => s.Trim())
                                      .ToList();

            if (_mode == "baseline")
            {
                foreach (var scene in sceneList)
                {
                    yield return LoadAndStabilizeScene(scene);
                    report.meshAudits.Add(AuditSceneMeshes(scene));
                    yield return MeasureCase(report, $"baseline_{scene}", scene, _warmUpSec, _measureSec, $"baseline_{scene}.png", "Unmodified Gate 0 baseline");
                    SaveReport(report);
                }
            }
            else if (_mode == "ablation")
            {
                string scene = sceneList.Count > 0 ? sceneList[0] : "Konoha_Naruto";
                yield return RunAblationSuite(report, scene);
            }
            else if (_mode == "presets")
            {
                var presetIndices = _presetsCsv.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => int.TryParse(s.Trim(), out int idx) ? idx : -1)
                    .Where(i => i >= 0 && i < QualitySettings.names.Length)
                    .ToList();

                foreach (var scene in sceneList)
                {
                    yield return LoadAndStabilizeScene(scene);
                    report.meshAudits.Add(AuditSceneMeshes(scene));
                    SaveReport(report);

                    foreach (int qIdx in presetIndices)
                    {
                        QualitySettings.SetQualityLevel(qIdx, true);
                        QualitySettings.vSyncCount = 0;
                        Application.targetFrameRate = -1;
                        // Give URP pipeline switch a few frames
                        for (int i = 0; i < 8; i++) yield return null;

                        string qName = QualitySettings.names[qIdx];
                        string caseName = $"preset_{qName}_{scene}";
                        yield return MeasureCase(report, caseName, scene, _warmUpSec, _measureSec, $"{caseName}.png", $"Quality={qName}");
                        SaveReport(report);

                        // Also measure Low at native 1.00 RenderScale if requested, to compare 0.85 vs 1.00 scientifically
                        if (_includeLowNativeScale && qIdx == 0)
                        {
                            var urpLow = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                            if (urpLow != null && Mathf.Abs(urpLow.renderScale - 1.0f) > 0.01f)
                            {
                                float prevScale = urpLow.renderScale;
                                urpLow.renderScale = 1.0f;
                                for (int i = 0; i < 6; i++) yield return null;
                                string nativeCase = $"preset_{qName}_Scale100_{scene}";
                                yield return MeasureCase(report, nativeCase, scene, _warmUpSec, _measureSec, $"{nativeCase}.png", $"Quality={qName} @ RenderScale=1.00");
                                urpLow.renderScale = prevScale;
                                SaveReport(report);
                            }
                        }
                    }
                }
            }

            report.errors.AddRange(_errorLogs);
            SaveReport(report);
            Debug.Log($"[GATE0_BENCH_DONE] mode={_mode} cases={report.results.Count} errors={report.errors.Count} out={_outDir}");

            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }

        IEnumerator LoadAndStabilizeScene(string sceneName)
        {
            if (!string.Equals(SceneManager.GetActiveScene().name, sceneName, StringComparison.OrdinalIgnoreCase))
            {
                var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
                while (op != null && !op.isDone) yield return null;
            }

            // Let LeafStage automaticCamera converge to deterministic pose (2 seconds)
            float settleEnd = Time.realtimeSinceStartup + 2.0f;
            while (Time.realtimeSinceStartup < settleEnd)
                yield return null;

            // Lock camera & input deterministically during measurement so every case shares exact framing
            var stage = FindObjectOfType<LeafStage>();
            if (stage != null)
            {
                stage.automaticCamera = false;
                stage.enabled = false;
            }
            yield return null;
        }

        IEnumerator RunAblationSuite(BenchmarkReport report, string scene)
        {
            // Case 0: Baseline untouched
            yield return LoadAndStabilizeScene(scene);
            report.meshAudits.Add(AuditSceneMeshes(scene));
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null)
            {
                _errorLogs.Add("No active UniversalRenderPipelineAsset found for ablation.");
                yield break;
            }

            int origMsaa = urp.msaaSampleCount;
            float origScale = urp.renderScale;
            float origShadowDist = urp.shadowDistance;
            bool origDepthTex = urp.supportsCameraDepthTexture;

            yield return MeasureCase(report, "ablation_0_baseline", scene, _ablationWarmUpSec, _ablationMeasureSec, "ablation_0_baseline.png", "Reference baseline (all enabled)");
            SaveReport(report);

            // Case 1: Disable Outline pass (SRPDefaultUnlit) on all materials
            var allMats = CollectSceneMaterials();
            foreach (var m in allMats) m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            yield return MeasureCase(report, "ablation_1_no_outline", scene, _ablationWarmUpSec, _ablationMeasureSec, "ablation_1_no_outline.png", "Contour/SRPDefaultUnlit pass disabled");
            foreach (var m in allMats) m.SetShaderPassEnabled("SRPDefaultUnlit", true);
            SaveReport(report);

            // Case 2a: Disable MSAA (1x)
            urp.msaaSampleCount = 1;
            yield return MeasureCase(report, "ablation_2_no_msaa", scene, _ablationWarmUpSec, _ablationMeasureSec, "ablation_2_no_msaa.png", "MSAA 4x -> Off (1x)");

            // Case 2b: MSAA 2x
            urp.msaaSampleCount = 2;
            yield return MeasureCase(report, "ablation_2b_msaa_2x", scene, _ablationWarmUpSec, _ablationMeasureSec, null, "MSAA 4x -> 2x");
            urp.msaaSampleCount = origMsaa;
            SaveReport(report);

            // Case 3: Disable Shadows
            var lights = FindObjectsOfType<Light>();
            var origLightShadows = lights.Select(l => l.shadows).ToArray();
            foreach (var l in lights) l.shadows = LightShadows.None;
            urp.shadowDistance = 0f;
            yield return MeasureCase(report, "ablation_3_no_shadows", scene, _ablationWarmUpSec, _ablationMeasureSec, "ablation_3_no_shadows.png", "Main light shadows disabled");
            for (int i = 0; i < lights.Length; i++) lights[i].shadows = origLightShadows[i];
            urp.shadowDistance = origShadowDist;
            SaveReport(report);

            // Case 4: Disable unused Camera Depth Texture
            urp.supportsCameraDepthTexture = false;
            yield return MeasureCase(report, "ablation_4_no_depthtex", scene, _ablationWarmUpSec, _ablationMeasureSec, null, "URP supportsCameraDepthTexture = false");
            urp.supportsCameraDepthTexture = origDepthTex;
            SaveReport(report);

            // Case 5: Switch Two-Sided Shadows -> One-Sided Shadows on all renderers
            var renderers = FindObjectsOfType<Renderer>();
            var origCast = renderers.Select(r => r.shadowCastingMode).ToArray();
            foreach (var r in renderers)
            {
                if (r.shadowCastingMode == ShadowCastingMode.TwoSided)
                    r.shadowCastingMode = ShadowCastingMode.On;
            }
            yield return MeasureCase(report, "ablation_5_onesided_shadows", scene, _ablationWarmUpSec, _ablationMeasureSec, null, "ShadowCastingMode TwoSided -> On");
            for (int i = 0; i < renderers.Length; i++) renderers[i].shadowCastingMode = origCast[i];
            SaveReport(report);

            // Case 6: RenderScale 0.75
            urp.renderScale = 0.75f;
            yield return MeasureCase(report, "ablation_6_scale_075", scene, _ablationWarmUpSec, _ablationMeasureSec, null, "RenderScale 1.0 -> 0.75");
            urp.renderScale = origScale;
            SaveReport(report);

            // Case 7: RenderScale 0.67 (~720p internal on 1080p)
            urp.renderScale = 0.67f;
            yield return MeasureCase(report, "ablation_7_scale_067", scene, _ablationWarmUpSec, _ablationMeasureSec, null, "RenderScale 1.0 -> 0.67");
            urp.renderScale = origScale;
            SaveReport(report);

            // Case 8: Combined Intel UHD Low candidate (MSAA Off + DepthTex Off + One-Sided Shadows + Street Contour Off + ShadowDist 50m + RenderScale 0.85)
            urp.msaaSampleCount = 1;
            urp.supportsCameraDepthTexture = false;
            urp.shadowDistance = 50f;
            urp.renderScale = 0.85f;
            foreach (var r in renderers)
            {
                if (r.shadowCastingMode == ShadowCastingMode.TwoSided)
                    r.shadowCastingMode = ShadowCastingMode.On;
            }
            foreach (var m in allMats)
            {
                if (m.name.IndexOf("Street", StringComparison.OrdinalIgnoreCase) >= 0)
                    m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            }
            yield return MeasureCase(report, "ablation_8_combined_low_preview", scene, _ablationWarmUpSec, _ablationMeasureSec, "ablation_8_combined_low_preview.png", "Combined: MSAA Off + DepthTex Off + 1-Sided Shadows + Street Contour Off + Scale 0.85");
            SaveReport(report);
        }

        static List<Material> CollectSceneMaterials()
        {
            var set = new HashSet<Material>();
            foreach (var r in FindObjectsOfType<Renderer>(true))
            {
                if (r.sharedMaterials == null) continue;
                foreach (var m in r.sharedMaterials)
                    if (m != null) set.Add(m);
            }
            return set.ToList();
        }

        static string GetHierarchyPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null)
            {
                parts.Add(t.name);
                t = t.parent;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        static SceneMeshAudit AuditSceneMeshes(string sceneName)
        {
            var audit = new SceneMeshAudit { sceneName = sceneName };
            var entries = new List<MeshEntry>();
            var renderers = FindObjectsOfType<Renderer>(true);
            audit.totalRenderers = renderers.Length;

            foreach (var r in renderers)
            {
                Mesh mesh = null;
                string rType = r.GetType().Name;
                if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null) mesh = mf.sharedMesh;
                }
                else if (r is SkinnedMeshRenderer smr)
                {
                    mesh = smr.sharedMesh;
                }

                if (mesh == null) continue;

                int tris = 0;
                for (int s = 0; s < mesh.subMeshCount; s++)
                    tris += (int)(mesh.GetIndexCount(s) / 3);

                bool isActive = r.gameObject.activeInHierarchy && r.enabled;
                audit.totalSceneTriangles += tris;
                if (isActive)
                {
                    audit.activeRenderers++;
                    audit.activeSceneTriangles += tris;
                }
                if (r.shadowCastingMode == ShadowCastingMode.TwoSided)
                    audit.twoSidedShadowRenderers++;

                var mat = r.sharedMaterial;
                entries.Add(new MeshEntry
                {
                    meshName = mesh.name,
                    objectPath = GetHierarchyPath(r.transform),
                    rendererType = rType,
                    triangles = tris,
                    vertices = mesh.vertexCount,
                    subMeshCount = mesh.subMeshCount,
                    materialName = mat != null ? mat.name : "NONE",
                    shaderName = (mat != null && mat.shader != null) ? mat.shader.name : "NONE",
                    shadowCastingMode = r.shadowCastingMode.ToString(),
                    activeInHierarchy = r.gameObject.activeInHierarchy,
                    rendererEnabled = r.enabled,
                    isVisible = r.isVisible,
                    passCount = (mat != null) ? mat.passCount : 0
                });
            }

            var top20 = entries.OrderByDescending(e => e.triangles).Take(20).ToList();
            for (int i = 0; i < top20.Count; i++)
                top20[i].rank = i + 1;
            audit.top20Meshes = top20;
            return audit;
        }

        IEnumerator MeasureCase(BenchmarkReport report, string caseName, string sceneName, float warmUpSec, float measureSec, string screenshotName, string notes)
        {
            _caseErrors = 0;
            _caseWarnings = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            Debug.Log($"[GATE0_BENCH] Starting '{caseName}' (warmUp={warmUpSec}s, measure={measureSec}s)...");

            // Warm-up phase
            float warmUpEnd = Time.realtimeSinceStartup + warmUpSec;
            while (Time.realtimeSinceStartup < warmUpEnd)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
            }

            // Capture screenshot right after warm-up (before timed window so PNG encode doesn't skew 1% low!)
            string savedShot = "";
            if (!string.IsNullOrEmpty(screenshotName))
            {
                yield return new WaitForEndOfFrame();
                savedShot = CaptureScreenPng(screenshotName);
                // Settle 5 frames after screenshot disk write
                for (int i = 0; i < 5; i++)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                }
            }

            // Measurement phase
            var frameTimesMs = new List<double>((int)(measureSec * 120));
            var cpuTimesMs = new List<double>();
            var cpuMainMs = new List<double>();
            var cpuRenderMs = new List<double>();
            var gpuTimesMs = new List<double>();

            double sumDrawCalls = 0, sumBatches = 0, sumSetPass = 0, sumTris = 0, sumVerts = 0;
            int recorderSamples = 0;

            double startWall = Time.realtimeSinceStartupAsDouble;
            double endWall = startWall + measureSec;
            double prevWall = startWall;

            while (Time.realtimeSinceStartupAsDouble < endWall)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;

                double now = Time.realtimeSinceStartupAsDouble;
                double dtMs = (now - prevWall) * 1000.0;
                prevWall = now;

                if (dtMs > 0.01 && dtMs < 5000.0)
                    frameTimesMs.Add(dtMs);

                uint count = FrameTimingManager.GetLatestTimings(1, _frameTimings);
                if (count > 0)
                {
                    var ft = _frameTimings[0];
                    if (ft.cpuFrameTime > 0.0 && ft.cpuFrameTime < 2000.0) cpuTimesMs.Add(ft.cpuFrameTime);
                    if (ft.cpuMainThreadFrameTime > 0.0 && ft.cpuMainThreadFrameTime < 2000.0) cpuMainMs.Add(ft.cpuMainThreadFrameTime);
                    if (ft.cpuRenderThreadFrameTime > 0.0 && ft.cpuRenderThreadFrameTime < 2000.0) cpuRenderMs.Add(ft.cpuRenderThreadFrameTime);
                    if (ft.gpuFrameTime > 0.0 && ft.gpuFrameTime < 2000.0) gpuTimesMs.Add(ft.gpuFrameTime);
                }

                if (_recDrawCalls.Valid)
                {
                    sumDrawCalls += _recDrawCalls.LastValue;
                    sumBatches += _recBatches.Valid ? _recBatches.LastValue : 0;
                    sumSetPass += _recSetPass.Valid ? _recSetPass.LastValue : 0;
                    sumTris += _recTris.Valid ? _recTris.LastValue : 0;
                    sumVerts += _recVerts.Valid ? _recVerts.LastValue : 0;
                    recorderSamples++;
                }
            }

            double actualSec = Time.realtimeSinceStartupAsDouble - startWall;
            int n = frameTimesMs.Count;
            double totalMs = frameTimesMs.Sum();
            double avgMs = n > 0 ? totalMs / n : 0.0;
            double avgFps = avgMs > 0.0 ? 1000.0 / avgMs : 0.0;

            var sortedDesc = frameTimesMs.OrderByDescending(x => x).ToList();
            int worst1PctCount = Math.Max(1, (int)Math.Ceiling(n * 0.01));
            int worst01PctCount = Math.Max(1, (int)Math.Ceiling(n * 0.001));
            double avgWorst1PctMs = n > 0 ? sortedDesc.Take(worst1PctCount).Average() : 0.0;
            double avgWorst01PctMs = n > 0 ? sortedDesc.Take(worst01PctCount).Average() : 0.0;
            double p99Ms = n > 0 ? sortedDesc[Math.Min(n - 1, worst1PctCount - 1)] : 0.0;
            double maxMs = n > 0 ? sortedDesc[0] : 0.0;
            double minMs = n > 0 ? sortedDesc[n - 1] : 0.0;

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            int qIdx = QualitySettings.GetQualityLevel();

            var res = new BenchmarkCaseResult
            {
                caseName = caseName,
                sceneName = sceneName,
                qualityLevelName = (qIdx >= 0 && qIdx < QualitySettings.names.Length) ? QualitySettings.names[qIdx] : "Unknown",
                qualityLevelIndex = qIdx,
                pipelineName = urp != null ? urp.name : (GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "Built-in"),
                screenWidth = Screen.width,
                screenHeight = Screen.height,
                renderScale = urp != null ? urp.renderScale : 1f,
                msaaSamples = urp != null ? urp.msaaSampleCount : QualitySettings.antiAliasing,
                shadowDistance = urp != null ? urp.shadowDistance : QualitySettings.shadowDistance,
                shadowCascadeCount = urp != null ? urp.shadowCascadeCount : QualitySettings.shadowCascades,
                shadowMapResolution = urp != null ? urp.mainLightShadowmapResolution : 0,
                softShadows = urp != null && urp.supportsSoftShadows,
                depthTextureEnabled = urp != null && urp.supportsCameraDepthTexture,
                vSyncCount = QualitySettings.vSyncCount,
                warmUpSeconds = warmUpSec,
                measureSecondsRequested = measureSec,
                measureSecondsActual = (float)actualSec,
                framesMeasured = n,
                avgFps = (float)avgFps,
                onePercentLowFps = avgWorst1PctMs > 0.0 ? (float)(1000.0 / avgWorst1PctMs) : 0f,
                pointOnePercentLowFps = avgWorst01PctMs > 0.0 ? (float)(1000.0 / avgWorst01PctMs) : 0f,
                minFps = maxMs > 0.0 ? (float)(1000.0 / maxMs) : 0f,
                maxFps = minMs > 0.0 ? (float)(1000.0 / minMs) : 0f,
                avgFrameMs = (float)avgMs,
                p99FrameMs = (float)p99Ms,
                avgCpuFrameMs = cpuTimesMs.Count > 0 ? (float)cpuTimesMs.Average() : 0f,
                avgCpuMainThreadMs = cpuMainMs.Count > 0 ? (float)cpuMainMs.Average() : 0f,
                avgCpuRenderThreadMs = cpuRenderMs.Count > 0 ? (float)cpuRenderMs.Average() : 0f,
                avgGpuFrameMs = gpuTimesMs.Count > 0 ? (float)gpuTimesMs.Average() : 0f,
                gpuTimingValidSamples = gpuTimesMs.Count,
                avgDrawCalls = recorderSamples > 0 ? Mathf.RoundToInt((float)(sumDrawCalls / recorderSamples)) : 0,
                avgBatches = recorderSamples > 0 ? Mathf.RoundToInt((float)(sumBatches / recorderSamples)) : 0,
                avgSetPassCalls = recorderSamples > 0 ? Mathf.RoundToInt((float)(sumSetPass / recorderSamples)) : 0,
                avgTriangles = recorderSamples > 0 ? Mathf.RoundToInt((float)(sumTris / recorderSamples)) : 0,
                avgVertices = recorderSamples > 0 ? Mathf.RoundToInt((float)(sumVerts / recorderSamples)) : 0,
                textureMemoryMB = _recTexMem.Valid ? _recTexMem.LastValue / (1024f * 1024f) : 0f,
                meshMemoryMB = _recMeshMem.Valid ? _recMeshMem.LastValue / (1024f * 1024f) : 0f,
                totalUsedMemoryMB = _recTotalMem.Valid ? _recTotalMem.LastValue / (1024f * 1024f) : 0f,
                gfxDriverMemoryMB = _recGfxMem.Valid ? _recGfxMem.LastValue / (1024f * 1024f) : 0f,
                screenshotFile = savedShot,
                runtimeErrors = _caseErrors,
                runtimeWarnings = _caseWarnings,
                notes = notes
            };

            report.results.Add(res);
            Debug.Log($"[GATE0_BENCH] Finished '{caseName}': AvgFPS={res.avgFps:F2}, 1%Low={res.onePercentLowFps:F2}, Frame={res.avgFrameMs:F2}ms (CPU={res.avgCpuFrameMs:F2}ms, GPU={res.avgGpuFrameMs:F2}ms), DC={res.avgDrawCalls}, Batches={res.avgBatches}, Tris={res.avgTriangles}, TexVRAM={res.textureMemoryMB:F1}MB");
        }

        string CaptureScreenPng(string fileName)
        {
            try
            {
                string fullPath = Path.Combine(_outDir, fileName);
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null)
                {
                    File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                    Destroy(tex);
                    return fileName;
                }
            }
            catch (Exception ex)
            {
                _errorLogs.Add($"Screenshot '{fileName}' failed: {ex.Message}");
            }
            return "";
        }

        void SaveReport(BenchmarkReport report)
        {
            Directory.CreateDirectory(_outDir);
            string jsonPath = Path.Combine(_outDir, $"benchmark_{_mode}.json");
            File.WriteAllText(jsonPath, JsonUtility.ToJson(report, true), Encoding.UTF8);

            // Also export a flat CSV for quick spreadsheet/report verification
            var sb = new StringBuilder();
            sb.AppendLine("Case,Scene,Quality,Pipeline,Resolution,Scale,MSAA,ShadowDist,Cascades,ShadowRes,SoftShadows,DepthTex,AvgFPS,1PctLowFPS,MinFPS,AvgMs,P99Ms,CpuMs,GpuMs,DrawCalls,Batches,SetPass,Triangles,TexMemMB,MeshMemMB,TotalMemMB,Errors");
            foreach (var r in report.results)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4}x{5},{6:F2},{7},{8:F0},{9},{10},{11},{12},{13:F2},{14:F2},{15:F2},{16:F2},{17:F2},{18:F2},{19:F2},{20},{21},{22},{23},{24:F1},{25:F1},{26:F1},{27}",
                    r.caseName, r.sceneName, r.qualityLevelName, r.pipelineName,
                    r.screenWidth, r.screenHeight, r.renderScale, r.msaaSamples,
                    r.shadowDistance, r.shadowCascadeCount, r.shadowMapResolution,
                    r.softShadows, r.depthTextureEnabled,
                    r.avgFps, r.onePercentLowFps, r.minFps,
                    r.avgFrameMs, r.p99FrameMs, r.avgCpuFrameMs, r.avgGpuFrameMs,
                    r.avgDrawCalls, r.avgBatches, r.avgSetPassCalls, r.avgTriangles,
                    r.textureMemoryMB, r.meshMemoryMB, r.totalUsedMemoryMB, r.runtimeErrors));
            }
            File.WriteAllText(Path.Combine(_outDir, $"benchmark_{_mode}.csv"), sb.ToString(), Encoding.UTF8);
        }
    }
}
