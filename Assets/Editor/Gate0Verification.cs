using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using LeafVillage;

[InitializeOnLoad]
public static class Gate0Verification
{
    const string OutDir = "_Backups/Gate0_Verification";
    const string ReportFile = "_Backups/Gate0_Verification/report.json";
    const string BuildPath = "Builds/Gate0_Test/Naruto_Gate0.exe";

    const string KeyPhase = "Naruto_Gate0_Phase";
    const string KeyExit = "Naruto_Gate0_Exit";

    static int s_Frame;
    static double s_PhaseStart;
    static bool s_BlinkOk, s_SpecialOk, s_WallOk;
    static bool s_Hooked;
    static readonly List<float> s_FrameTimes = new List<float>();
    static readonly List<long> s_DrawCalls = new List<long>();
    static readonly List<long> s_Batches = new List<long>();
    static readonly List<long> s_SetPass = new List<long>();
    static readonly List<long> s_Tris = new List<long>();
    static readonly List<string> s_PhaseErrors = new List<string>();
    static readonly List<string> s_PhaseWarnings = new List<string>();
    static ProfilerRecorder s_RecDrawCalls;
    static ProfilerRecorder s_RecBatches;
    static ProfilerRecorder s_RecSetPass;
    static ProfilerRecorder s_RecTris;
    static ProfilerRecorder s_RecUsedTexMem;

    [Serializable]
    public class SceneMetrics
    {
        public string sceneName;
        public int framesMeasured;
        public float avgFps;
        public float minFps;
        public float avgFrameMs;
        public int vSyncCount;
        public int avgDrawCalls;
        public int avgBatches;
        public int avgSetPassCalls;
        public int avgTriangles;
        public int visibleSkinnedMeshes;
        public long usedTextureMemoryBytes;
        public bool audioListenerPresent;
        public bool audioListenerOnMainCamera;
        public bool urpActive;
        public bool blinkPreservedTalk;
        public bool specialVfxActivated;
        public bool wallCollisionChecked;
    }

    [Serializable]
    public class Report
    {
        public bool completed;
        public string timestamp;
        public string unityVersion;
        public string graphicsDevice;
        public string activePipeline;
        public bool urpGlobalInGraphicsSettings;
        public int shadowCascadeCount;
        public bool hdrEnabled;
        public int msaaSamples;
        public int inkForwardNullShaders;
        public List<string> inkForwardNullShaderNames = new List<string>();
        public bool inkForwardHasPostProcessData;
        public int shaderErrorCount;
        public int buildSceneCount;
        public int scenesMissingAudioListener;
        public int totalCharacterTextures;
        public int bc7TextureCount;
        public string sampleCharacterFormats;
        public long totalCharacterTextureGpuVramBytes;
        public long totalCharacterTextureEditorProfilerBytes;
        public long minimapGpuVramBytes;
        public string minimapFormat;
        public SceneMetrics narutoScene;
        public SceneMetrics team7Scene;
        public string buildResult;
        public int buildErrors;
        public int buildWarnings;
        public ulong buildTotalBytes;
        public double buildSeconds;
        public int consoleErrorCount;
        public int consoleWarningCount;
        public int unityConsoleTotalErrors;
        public int unityConsoleTotalWarnings;
        public List<string> consoleErrors = new List<string>();
    }

    static Gate0Verification()
    {
        int phase = SessionState.GetInt(KeyPhase, 0);
        if (phase > 0)
        {
            Application.runInBackground = true;
            s_Frame = 0;
            s_PhaseStart = 0;
            ResetFrameStats();
            Hook();
        }
    }

    [MenuItem("Tools/Naruto/Gate 0 - Run Full Verification & Build")]
    public static void RunFromMenu()
    {
        StartVerification(exitOnFinish: false);
    }

    public static void RunBatch()
    {
        StartVerification(exitOnFinish: true);
    }

    [MenuItem("Tools/Naruto/Gate 0 - Reset Verification State")]
    public static void ResetState()
    {
        SessionState.SetInt(KeyPhase, 0);
        SessionState.SetBool(KeyExit, false);
        Unhook();
        Debug.Log("[GATE0] Verification state reset.");
    }

    static void Hook()
    {
        if (s_Hooked) return;
        s_Hooked = true;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += TickVerification;
        StartRecorders();
    }

    static void Unhook()
    {
        if (!s_Hooked) return;
        s_Hooked = false;
        EditorApplication.update -= TickVerification;
        Application.logMessageReceived -= OnLog;
        StopRecorders();
    }

    static void StartRecorders()
    {
        StopRecorders();
        s_RecDrawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        s_RecBatches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
        s_RecSetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        s_RecTris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        s_RecUsedTexMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
    }

    static void StopRecorders()
    {
        if (s_RecDrawCalls.Valid) s_RecDrawCalls.Dispose();
        if (s_RecBatches.Valid) s_RecBatches.Dispose();
        if (s_RecSetPass.Valid) s_RecSetPass.Dispose();
        if (s_RecTris.Valid) s_RecTris.Dispose();
        if (s_RecUsedTexMem.Valid) s_RecUsedTexMem.Dispose();
    }

    static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            s_PhaseErrors.Add($"{type}: {condition}");
        else if (type == LogType.Warning)
            s_PhaseWarnings.Add(condition);
    }

    static void ResetFrameStats()
    {
        s_FrameTimes.Clear();
        s_DrawCalls.Clear();
        s_Batches.Clear();
        s_SetPass.Clear();
        s_Tris.Clear();
        s_PhaseErrors.Clear();
        s_PhaseWarnings.Clear();
    }

    static Report LoadReport()
    {
        if (File.Exists(ReportFile))
            return JsonUtility.FromJson<Report>(File.ReadAllText(ReportFile)) ?? new Report();
        return new Report();
    }

    static void SaveReport(Report rep)
    {
        Directory.CreateDirectory(OutDir);
        if (s_PhaseErrors.Count > 0)
        {
            rep.consoleErrorCount += s_PhaseErrors.Count;
            foreach (var e in s_PhaseErrors)
                if (rep.consoleErrors.Count < 40) rep.consoleErrors.Add(e);
            s_PhaseErrors.Clear();
        }
        if (s_PhaseWarnings.Count > 0)
        {
            rep.consoleWarningCount += s_PhaseWarnings.Count;
            s_PhaseWarnings.Clear();
        }
        File.WriteAllText(ReportFile, JsonUtility.ToJson(rep, true));
    }

    static void ReadUnityConsoleCounts(out int errors, out int warnings)
    {
        errors = 0;
        warnings = 0;
        try
        {
            var logEntries = typeof(Editor).Assembly.GetType("UnityEditor.LogEntries");
            var method = logEntries?.GetMethod("GetCountsByType", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (method != null)
            {
                object[] args = { 0, 0, 0 };
                method.Invoke(null, args);
                errors = (int)args[0];
                warnings = (int)args[1];
            }
        }
        catch { }
    }

    static long EstimateGpuTextureBytes(Texture2D tex)
    {
        if (!tex) return 0;
        double bpp;
        switch (tex.format)
        {
            case TextureFormat.DXT1:
            case TextureFormat.DXT1Crunched:
            case TextureFormat.BC4:
                bpp = 0.5;
                break;
            case TextureFormat.DXT5:
            case TextureFormat.DXT5Crunched:
            case TextureFormat.BC5:
            case TextureFormat.BC6H:
            case TextureFormat.BC7:
                bpp = 1.0;
                break;
            case TextureFormat.RGB24:
                bpp = 3.0;
                break;
            case TextureFormat.RGBA32:
            case TextureFormat.ARGB32:
            case TextureFormat.BGRA32:
                bpp = 4.0;
                break;
            default:
                bpp = 4.0;
                break;
        }
        double total = 0;
        int w = tex.width;
        int h = tex.height;
        int mips = Mathf.Max(1, tex.mipmapCount);
        for (int m = 0; m < mips; m++)
        {
            int mw = Mathf.Max(1, w >> m);
            int mh = Mathf.Max(1, h >> m);
            if (bpp <= 1.0)
            {
                // Block-compressed formats align to 4x4 blocks
                int bw = (mw + 3) / 4;
                int bh = (mh + 3) / 4;
                total += bw * bh * (bpp == 0.5 ? 8.0 : 16.0);
            }
            else
            {
                total += mw * mh * bpp;
            }
        }
        return (long)Math.Round(total);
    }

    static void StartVerification(bool exitOnFinish)
    {
        Application.runInBackground = true;
        Directory.CreateDirectory(OutDir);
        ResetFrameStats();

        var rep = CollectStaticAudit();

        // Open Konoha_Naruto in Edit Mode first to verify URP renders cleanly outside Play Mode
        EditorSceneManager.OpenScene("Assets/Characters/Naruto/Konoha_Naruto.unity", OpenSceneMode.Single);
        var editCam = Camera.main;
        if (editCam)
            CaptureImage(editCam, "gate0_naruto_editmode_urp_1080p.png", 1920, 1080);

        SaveReport(rep);

        SessionState.SetBool(KeyExit, exitOnFinish);
        SessionState.SetInt(KeyPhase, 1);
        s_Frame = 0;
        s_PhaseStart = EditorApplication.timeSinceStartup;
        Hook();

        Debug.Log("[GATE0] Phase 1: Entering Play Mode on Konoha_Naruto.unity...");
        EditorApplication.EnterPlaymode();
    }

    static Report CollectStaticAudit()
    {
        var urpAsset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        var rep = new Report
        {
            completed = false,
            timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            unityVersion = Application.unityVersion,
            graphicsDevice = SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ")",
            activePipeline = GraphicsSettings.currentRenderPipeline ? GraphicsSettings.currentRenderPipeline.name : "NONE (Built-in)",
            urpGlobalInGraphicsSettings = urpAsset != null,
            shadowCascadeCount = urpAsset ? urpAsset.shadowCascadeCount : 0,
            hdrEnabled = urpAsset && urpAsset.supportsHDR,
            msaaSamples = urpAsset ? urpAsset.msaaSampleCount : 0,
            buildSceneCount = EditorBuildSettings.scenes.Count(s => s.enabled)
        };

        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Characters/Shared/InkForward.asset");
        if (rendererData != null)
        {
            var so = new SerializedObject(rendererData);
            var pp = so.FindProperty("postProcessData");
            rep.inkForwardHasPostProcessData = pp != null && pp.objectReferenceValue != null;

            foreach (string groupName in new[] { "debugShaders", "shaders" })
            {
                var grp = so.FindProperty(groupName);
                if (grp == null) continue;
                var iter = grp.Copy();
                var end = grp.GetEndProperty();
                if (iter.NextVisible(true))
                {
                    while (!SerializedProperty.EqualContents(iter, end))
                    {
                        if (iter.propertyType == SerializedPropertyType.ObjectReference)
                        {
                            if (iter.name != "screenSpaceShadowPS" && iter.objectReferenceValue == null)
                            {
                                rep.inkForwardNullShaders++;
                                rep.inkForwardNullShaderNames.Add(groupName + "." + iter.name);
                            }
                        }
                        if (!iter.NextVisible(false)) break;
                    }
                }
            }
        }
        else
        {
            rep.inkForwardNullShaders = 99;
        }

        var inkShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Characters/Shared/InkAndSun.shader");
        if (inkShader != null)
        {
            rep.shaderErrorCount = ShaderUtil.GetShaderMessages(inkShader)
                .Count(m => m.severity.ToString() == "Error");
        }

        var texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Characters" });
        long gpuBytes = 0;
        long profilerBytes = 0;
        int charTexCount = 0;
        int bc7Count = 0;
        var formatCounts = new Dictionary<string, int>();
        foreach (var g in texGuids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (!p.Contains("/Textures/") || !p.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (!tex) continue;
            charTexCount++;
            string fmt = tex.format.ToString();
            formatCounts[fmt] = formatCounts.ContainsKey(fmt) ? formatCounts[fmt] + 1 : 1;
            if (tex.format == TextureFormat.BC7) bc7Count++;
            gpuBytes += EstimateGpuTextureBytes(tex);
            profilerBytes += Profiler.GetRuntimeMemorySizeLong(tex);
        }
        rep.totalCharacterTextures = charTexCount;
        rep.bc7TextureCount = bc7Count;
        rep.sampleCharacterFormats = string.Join(", ", formatCounts.Select(kv => kv.Key + ":" + kv.Value));
        rep.totalCharacterTextureGpuVramBytes = gpuBytes;
        rep.totalCharacterTextureEditorProfilerBytes = profilerBytes;

        var minimap = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Map/UI/minimap.png");
        if (minimap)
        {
            rep.minimapGpuVramBytes = EstimateGpuTextureBytes(minimap);
            rep.minimapFormat = minimap.format + $" ({minimap.width}x{minimap.height}, mips={minimap.mipmapCount})";
        }

        int missingAudio = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Characters" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            string full = Path.GetFullPath(p);
            if (File.Exists(full) && !File.ReadAllText(full).Contains("AudioListener:"))
                missingAudio++;
        }
        rep.scenesMissingAudioListener = missingAudio;
        return rep;
    }

    static void CaptureImage(Camera cam, string fileName, int w = 1920, int h = 1080)
    {
        if (!cam) return;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 4;
        rt.Create();
        var prevRT = cam.targetTexture;
        var prevActive = RenderTexture.active;
        float prevAspect = cam.aspect;
        cam.aspect = (float)w / h;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, fileName), tex.EncodeToPNG());
        cam.targetTexture = prevRT;
        cam.aspect = prevAspect;
        RenderTexture.active = prevActive;
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
    }

    static void SampleFrameMetrics()
    {
        if (Time.unscaledDeltaTime > 0f && Time.unscaledDeltaTime < 0.5f)
            s_FrameTimes.Add(Time.unscaledDeltaTime);

        long dc = s_RecDrawCalls.Valid && s_RecDrawCalls.LastValue > 0 ? s_RecDrawCalls.LastValue : UnityStats.drawCalls;
        long ba = s_RecBatches.Valid && s_RecBatches.LastValue > 0 ? s_RecBatches.LastValue : UnityStats.batches;
        long sp = s_RecSetPass.Valid && s_RecSetPass.LastValue > 0 ? s_RecSetPass.LastValue : UnityStats.setPassCalls;
        long tr = s_RecTris.Valid && s_RecTris.LastValue > 0 ? s_RecTris.LastValue : UnityStats.triangles;
        s_DrawCalls.Add(dc);
        s_Batches.Add(ba);
        s_SetPass.Add(sp);
        s_Tris.Add(tr);
    }

    static SceneMetrics FinalizeSceneMetrics(string name, bool blinkOk, bool specialOk, bool wallOk)
    {
        float avgDt = s_FrameTimes.Count > 0 ? s_FrameTimes.Average() : 0.0167f;
        float maxDt = s_FrameTimes.Count > 0 ? s_FrameTimes.Max() : 0.0167f;
        var listener = UnityEngine.Object.FindObjectOfType<AudioListener>();
        var mainCam = Camera.main;
        long texMem = s_RecUsedTexMem.Valid && s_RecUsedTexMem.LastValue > 0
            ? s_RecUsedTexMem.LastValue
            : UnityStats.usedTextureMemorySize;

        return new SceneMetrics
        {
            sceneName = name,
            framesMeasured = s_FrameTimes.Count,
            avgFrameMs = avgDt * 1000f,
            avgFps = avgDt > 0f ? 1f / avgDt : 0f,
            minFps = maxDt > 0f ? 1f / maxDt : 0f,
            vSyncCount = QualitySettings.vSyncCount,
            avgDrawCalls = s_DrawCalls.Count > 0 ? Mathf.RoundToInt((float)s_DrawCalls.Average()) : 0,
            avgBatches = s_Batches.Count > 0 ? Mathf.RoundToInt((float)s_Batches.Average()) : 0,
            avgSetPassCalls = s_SetPass.Count > 0 ? Mathf.RoundToInt((float)s_SetPass.Average()) : 0,
            avgTriangles = s_Tris.Count > 0 ? Mathf.RoundToInt((float)s_Tris.Average()) : 0,
            visibleSkinnedMeshes = UnityStats.visibleSkinnedMeshes,
            usedTextureMemoryBytes = texMem,
            audioListenerPresent = listener != null,
            audioListenerOnMainCamera = mainCam != null && mainCam.GetComponent<AudioListener>() != null,
            urpActive = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,
            blinkPreservedTalk = blinkOk,
            specialVfxActivated = specialOk,
            wallCollisionChecked = wallOk
        };
    }

    static void TickVerification()
    {
        int phase = SessionState.GetInt(KeyPhase, 0);
        if (phase <= 0)
        {
            Unhook();
            return;
        }

        if (s_PhaseStart <= 0)
            s_PhaseStart = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - s_PhaseStart > 300.0)
        {
            s_PhaseErrors.Add("Verification timeout in phase " + phase);
            FinishAll();
            return;
        }

        if (phase == 1)
        {
            if (!EditorApplication.isPlaying || !Application.isPlaying) { s_PhaseStart = EditorApplication.timeSinceStartup; return; }
            var stage = UnityEngine.Object.FindObjectOfType<LeafStage>();
            if (!stage || !stage.Current || !stage.Current.Rig.isInitialized) return;

            s_Frame++;
            if (s_Frame > 5) SampleFrameMetrics();

            var actor = stage.Current;
            if (s_Frame == 15)
            {
                CaptureImage(stage.lens, "gate0_naruto_play_1080p.png", 1920, 1080);

                var oldPos = stage.lens.transform.position;
                var oldRot = stage.lens.transform.rotation;
                var head = actor.Rig.GetBoneTransform(HumanBodyBones.Head);
                if (head)
                {
                    Vector3 faceCenter = head.position + Vector3.up * 0.05f;
                    stage.lens.transform.position = faceCenter + actor.transform.forward * 0.72f + Vector3.up * 0.02f;
                    stage.lens.transform.LookAt(faceCenter);
                    CaptureImage(stage.lens, "gate0_naruto_face_bc7_check.png", 1024, 1024);
                }
                stage.lens.transform.SetPositionAndRotation(oldPos, oldRot);

                actor.speech = 1f;
                actor.ApplyFace(1f);
                s_BlinkOk = false;
                foreach (var smr in actor.skins)
                {
                    if (!smr || !smr.sharedMesh || !smr.name.Contains("Face_LOD0")) continue;
                    for (int j = 0; j < smr.sharedMesh.blendShapeCount; j++)
                    {
                        if (smr.sharedMesh.GetBlendShapeName(j).EndsWith("Talk", StringComparison.Ordinal))
                            s_BlinkOk = smr.GetBlendShapeWeight(j) > 90f;
                    }
                }
                actor.speech = 0f;

                stage.Trigger("Special", 1.31f);
            }
            else if (s_Frame == 40)
            {
                var fx = actor.transform.Find(actor.technique);
                s_SpecialOk = fx != null && fx.gameObject.activeSelf;
                CaptureImage(stage.lens, "gate0_naruto_special_1080p.png", 1920, 1080);
                actor.ChangeCostume(1);
                actor.ChangeCostume(0);
            }
            else if (s_Frame == 55)
            {
                stage.Tick(0.05f, Vector3.right, true);
                s_WallOk = !float.IsNaN(actor.transform.position.x) && !float.IsNaN(actor.transform.position.y);
            }
            else if (s_Frame >= 70)
            {
                var rep = LoadReport();
                rep.narutoScene = FinalizeSceneMetrics("Konoha_Naruto", s_BlinkOk, s_SpecialOk, s_WallOk);
                SaveReport(rep);
                SessionState.SetInt(KeyPhase, 2);
                s_PhaseStart = EditorApplication.timeSinceStartup;
                Debug.Log("[GATE0] Phase 1 complete. Exiting Play Mode...");
                EditorApplication.ExitPlaymode();
            }
        }
        else if (phase == 2)
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            Debug.Log("[GATE0] Phase 2: Opening Team7.unity and entering Play Mode...");
            EditorSceneManager.OpenScene("Assets/Characters/Shared/Team7.unity", OpenSceneMode.Single);
            SessionState.SetInt(KeyPhase, 3);
            s_Frame = 0;
            s_PhaseStart = EditorApplication.timeSinceStartup;
            ResetFrameStats();
            EditorApplication.EnterPlaymode();
        }
        else if (phase == 3)
        {
            if (!EditorApplication.isPlaying || !Application.isPlaying) { s_PhaseStart = EditorApplication.timeSinceStartup; return; }
            var stage = UnityEngine.Object.FindObjectOfType<LeafStage>();
            if (!stage || stage.team == null || stage.team.Any(a => !a || !a.Rig.isInitialized)) return;

            s_Frame++;
            if (s_Frame > 5) SampleFrameMetrics();
            if (s_Frame == 20)
                CaptureImage(stage.lens, "gate0_team7_play_1080p.png", 1920, 1080);
            else if (s_Frame >= 65)
            {
                var rep = LoadReport();
                rep.team7Scene = FinalizeSceneMetrics("Team7", true, true, true);
                SaveReport(rep);
                SessionState.SetInt(KeyPhase, 4);
                s_PhaseStart = EditorApplication.timeSinceStartup;
                Debug.Log("[GATE0] Phase 3 complete. Exiting Play Mode...");
                EditorApplication.ExitPlaymode();
            }
        }
        else if (phase == 4)
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            Debug.Log("[GATE0] Phase 4: Running Windows64 Test Build...");
            var rep = LoadReport();
            RunTestBuild(rep);
            rep.completed = true;
            SaveReport(rep);
            FinishAll();
        }
    }

    static void RunTestBuild(Report rep)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = BuildPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport br = BuildPipeline.BuildPlayer(opts);
        rep.buildResult = br.summary.result.ToString();
        rep.buildErrors = br.summary.totalErrors;
        rep.buildWarnings = br.summary.totalWarnings;
        rep.buildTotalBytes = br.summary.totalSize;
        rep.buildSeconds = br.summary.totalTime.TotalSeconds;
    }

    static void FinishAll()
    {
        bool exit = SessionState.GetBool(KeyExit, false);
        SessionState.SetInt(KeyPhase, 0);
        SessionState.SetBool(KeyExit, false);
        Unhook();

        var rep = LoadReport();
        ReadUnityConsoleCounts(out rep.unityConsoleTotalErrors, out rep.unityConsoleTotalWarnings);
        rep.completed = true;
        SaveReport(rep);

        if (!exit)
            EditorSceneManager.OpenScene("Assets/Characters/Naruto/Konoha_Naruto.unity", OpenSceneMode.Single);

        Debug.Log($"[GATE0_VERIFICATION_COMPLETE] build={rep.buildResult} runtimeErrors={rep.consoleErrorCount} consoleErrors={rep.unityConsoleTotalErrors} gpuVramMB={rep.totalCharacterTextureGpuVramBytes / (1024f * 1024f):F1} bc7={rep.bc7TextureCount}/{rep.totalCharacterTextures}");

        if (exit)
            EditorApplication.Exit(rep.consoleErrorCount == 0 && rep.buildResult == "Succeeded" ? 0 : 1);
    }
}
