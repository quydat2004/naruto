using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NarutoGame.Core
{
    /// <summary>
    /// Central runtime manager for Graphics Quality (Thấp / Trung bình / Cao),
    /// Display Mode (Toàn màn hình / Cửa sổ), Resolution, Render Scale, VSync, FPS Cap, and outline toggle.
    /// Persists user display/graphics choices cleanly across sessions while respecting CLI QA flags.
    /// </summary>
    public sealed class GraphicsQualityManager : MonoBehaviour
    {
        const string KeywordOutlineOff = "_LEAF_OUTLINE_OFF";
        const string PrefPrefix = "NarutoVS_";
        const string PrefTier = PrefPrefix + "QualityTier";
        const string PrefRenderScale = PrefPrefix + "RenderScale";
        const string PrefVSync = PrefPrefix + "VSync";
        const string PrefFullscreen = PrefPrefix + "Fullscreen";
        const string PrefWinW = PrefPrefix + "WinW";
        const string PrefWinH = PrefPrefix + "WinH";

        public static readonly Vector2Int[] ResolutionPresets =
        {
            new Vector2Int(1280, 720),
            new Vector2Int(1600, 900),
            new Vector2Int(1920, 1080)
        };

        public static GraphicsQualityManager Instance { get; private set; }

        [SerializeField] GraphicsQualityConfig config;

        public GraphicsQualityTier CurrentTier { get; private set; } = GraphicsQualityTier.Medium;
        public float CurrentRenderScale { get; private set; } = 0.86f;
        public bool VSyncEnabled { get; private set; } = false;
        public int TargetFrameRate { get; private set; } = -1;
        public bool CharacterOutlineEnabled { get; private set; } = true;
        public FullScreenMode CurrentDisplayMode { get; private set; } = FullScreenMode.FullScreenWindow;
        public bool IsFullscreen => CurrentDisplayMode != FullScreenMode.Windowed;
        public int WindowedWidth { get; private set; } = 1600;
        public int WindowedHeight { get; private set; } = 900;

        public event Action<GraphicsQualityTier> OnQualityTierChanged;
        public event Action<FullScreenMode> OnDisplayModeChanged;

        bool _cliOverrideActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoInitialize()
        {
            if (Instance != null) return;
            var go = new GameObject("[GraphicsQualityManager]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GraphicsQualityManager>();
        }

        static bool HasCliOverrideFlag()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "-vsshowcase", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-skillqa", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsarchitecture", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsatmosphere", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsstills", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsloco", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsmovetest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vscollisiontest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsdoortest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsworldtest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsbench", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsuitest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-screen-fullscreen", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _cliOverrideActive = HasCliOverrideFlag();
            if (config == null)
                config = Resources.Load<GraphicsQualityConfig>("GraphicsQualityConfig");

            SceneManager.sceneLoaded += HandleSceneLoaded;

            // Initialize current screen tracking from active Unity player window
            CurrentDisplayMode = Screen.fullScreenMode;
            if (CurrentDisplayMode == FullScreenMode.Windowed && Screen.width >= 640 && Screen.height >= 360)
            {
                WindowedWidth = Screen.width;
                WindowedHeight = Screen.height;
            }
            else
            {
                int savedW = PlayerPrefs.GetInt(PrefWinW, 1600);
                int savedH = PlayerPrefs.GetInt(PrefWinH, 900);
                WindowedWidth = Mathf.Clamp(savedW, 1024, 3840);
                WindowedHeight = Mathf.Clamp(savedH, 576, 2160);
            }

            int defaultIdx = config != null ? (int)config.defaultTier : Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, 2);
            if (!_cliOverrideActive && PlayerPrefs.HasKey(PrefTier))
                defaultIdx = Mathf.Clamp(PlayerPrefs.GetInt(PrefTier, defaultIdx), 0, 2);

            ApplyTier((GraphicsQualityTier)Mathf.Clamp(defaultIdx, 0, 2), applyExpensiveChanges: true, savePref: false);

            if (!_cliOverrideActive)
            {
                if (PlayerPrefs.HasKey(PrefRenderScale))
                    SetRenderScale(PlayerPrefs.GetFloat(PrefRenderScale, CurrentRenderScale), savePref: false);
                if (PlayerPrefs.HasKey(PrefVSync))
                    SetVSync(PlayerPrefs.GetInt(PrefVSync, VSyncEnabled ? 1 : 0) != 0, savePref: false);
                if (PlayerPrefs.HasKey(PrefFullscreen))
                {
                    bool wantFs = PlayerPrefs.GetInt(PrefFullscreen, 1) != 0;
                    SetDisplayMode(wantFs, WindowedWidth, WindowedHeight, savePref: false);
                }
            }
        }

        void Update()
        {
            // Standard PC shortcut: Alt + Enter toggles Fullscreen <-> Windowed anytime!
            if (!_cliOverrideActive && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) && Input.GetKeyDown(KeyCode.Return))
                SetDisplayMode(!IsFullscreen);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyCameraAntialiasingForTier(CurrentTier);
        }

        public void ApplyTier(GraphicsQualityTier tier, bool applyExpensiveChanges = true, bool savePref = false)
        {
            int idx = Mathf.Clamp((int)tier, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            QualitySettings.SetQualityLevel(idx, applyExpensiveChanges);
            CurrentTier = (GraphicsQualityTier)idx;

            var preset = config != null ? config.GetPreset(CurrentTier) : null;
            if (preset != null)
            {
                if (preset.pipelineAsset != null && QualitySettings.renderPipeline != preset.pipelineAsset)
                    QualitySettings.renderPipeline = preset.pipelineAsset;

                SetRenderScale(preset.defaultRenderScale, savePref: false);
                SetCharacterOutline(preset.enableCharacterOutline);
                SetVSync(preset.defaultVSync, savePref: false);
                QualitySettings.lodBias = preset.lodBias;
            }
            else
            {
                SyncFromActivePipeline();
            }

            // Per-texture Aniso (8x-16x on cobblestones/walls/roofs/heroes without taxing shadows/VFX/UI) on Low/Medium; ForceEnable on High!
            QualitySettings.anisotropicFiltering = CurrentTier == GraphicsQualityTier.High
                ? AnisotropicFiltering.ForceEnable
                : AnisotropicFiltering.Enable;

            // Avoid the fullscreen SMAA passes on integrated graphics at Low.
            ApplyCameraAntialiasingForTier(CurrentTier);

            if (savePref && !_cliOverrideActive)
            {
                PlayerPrefs.SetInt(PrefTier, (int)CurrentTier);
                PlayerPrefs.SetFloat(PrefRenderScale, CurrentRenderScale);
                PlayerPrefs.SetInt(PrefVSync, VSyncEnabled ? 1 : 0);
                PlayerPrefs.Save();
            }

            OnQualityTierChanged?.Invoke(CurrentTier);
        }

        public void SetDisplayMode(bool fullscreen, int preferredWidth = 0, int preferredHeight = 0, bool savePref = true)
        {
            int sysW = Display.main != null && Display.main.systemWidth >= 640 ? Display.main.systemWidth : 1920;
            int sysH = Display.main != null && Display.main.systemHeight >= 360 ? Display.main.systemHeight : 1080;

            if (preferredWidth >= 640 && preferredHeight >= 360)
            {
                WindowedWidth = preferredWidth;
                WindowedHeight = preferredHeight;
            }

            if (fullscreen)
            {
                CurrentDisplayMode = FullScreenMode.FullScreenWindow;
                Screen.SetResolution(sysW, sysH, FullScreenMode.FullScreenWindow);
            }
            else
            {
                // Clamp windowed size gently if larger than monitor so window title bar remains grabbable!
                int w = WindowedWidth;
                int h = WindowedHeight;
                if (w > sysW || h > sysH)
                {
                    w = Mathf.Min(w, Mathf.Max(1280, sysW - 80));
                    h = Mathf.Min(h, Mathf.Max(720, sysH - 96));
                }
                CurrentDisplayMode = FullScreenMode.Windowed;
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
            }

            if (savePref && !_cliOverrideActive)
            {
                PlayerPrefs.SetInt(PrefFullscreen, fullscreen ? 1 : 0);
                PlayerPrefs.SetInt(PrefWinW, WindowedWidth);
                PlayerPrefs.SetInt(PrefWinH, WindowedHeight);
                PlayerPrefs.Save();
            }

            OnDisplayModeChanged?.Invoke(CurrentDisplayMode);
        }

        public void SetWindowedResolution(int width, int height, bool savePref = true)
        {
            if (width < 640 || height < 360) return;
            WindowedWidth = width;
            WindowedHeight = height;

            if (CurrentDisplayMode == FullScreenMode.Windowed)
                Screen.SetResolution(width, height, FullScreenMode.Windowed);

            if (savePref && !_cliOverrideActive)
            {
                PlayerPrefs.SetInt(PrefWinW, WindowedWidth);
                PlayerPrefs.SetInt(PrefWinH, WindowedHeight);
                PlayerPrefs.Save();
            }
        }

        void ApplyCameraAntialiasingForTier(GraphicsQualityTier tier)
        {
            Shader.SetGlobalFloat("_VillageWaterDepth", 0f);
            // The street meshes contain awnings and balconies. Small trim casts
            // shadows only on High to keep the integrated-GPU preset affordable.
            var streets = GameObject.Find("Konoha_VerticalSlice_World/VillageStreets");
            if (streets)
                foreach (var cell in streets.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (cell.sharedMaterial != null && !cell.sharedMaterial.enableInstancing)
                        cell.sharedMaterial.enableInstancing = true;
                    bool casts = tier == GraphicsQualityTier.High ||
                        (tier == GraphicsQualityTier.Medium && cell.name.StartsWith("Street_"));
                    cell.shadowCastingMode = casts ? UnityEngine.Rendering.ShadowCastingMode.On :
                        UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            var mainCam = Camera.main;
            if (mainCam == null) return;
            var urpCam = mainCam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) return;
            if (streets)
            {
                bool high = tier == GraphicsQualityTier.High;
                // Full district FBXs (and their spatial cells) control dynamic shadows per tier:
                // Low reserves shadows for actors, avenue trees & props; Medium skips indoor furniture & perimeter foliage cards.
                foreach (var cell in streets.transform.parent.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string id = cell.name;
                    if (id.StartsWith("VS_Konoha_IntFurn") || id.StartsWith("VS_Konoha_LandmarkFurniture") || id.StartsWith("VS_Konoha_FoliageCards"))
                        cell.shadowCastingMode = high ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    else if (id.StartsWith("VS_Konoha_District_Center") || id.StartsWith("VS_Konoha_Landmarks"))
                        cell.shadowCastingMode = tier == GraphicsQualityTier.Low ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
                urpCam.requiresDepthTexture = high;
                Shader.SetGlobalFloat("_VillageWaterDepth", high ? 1f : 0f);
                mainCam.farClipPlane = high ? 620f : (tier == GraphicsQualityTier.Low ? 295f : 370f);
            }

            if (tier == GraphicsQualityTier.Low)
            {
                urpCam.antialiasing = AntialiasingMode.None;
            }
            else if (tier == GraphicsQualityTier.Medium)
            {
                urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                urpCam.antialiasingQuality = AntialiasingQuality.Low;
            }
            else
            {
                urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                urpCam.antialiasingQuality = AntialiasingQuality.High;
            }
        }

        public void SetRenderScale(float scale, bool savePref = false)
        {
            CurrentRenderScale = Mathf.Clamp(scale, 0.5f, CurrentTier == GraphicsQualityTier.High ? 1.5f : 1f);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
                urp.renderScale = CurrentRenderScale;

            if (savePref && !_cliOverrideActive)
            {
                PlayerPrefs.SetFloat(PrefRenderScale, CurrentRenderScale);
                PlayerPrefs.Save();
            }
        }

        public void SetVSync(bool enabled, bool savePref = false)
        {
            VSyncEnabled = enabled;
            QualitySettings.vSyncCount = enabled ? 1 : 0;
            if (enabled)
                Application.targetFrameRate = -1;
            else
                Application.targetFrameRate = TargetFrameRate;

            if (savePref && !_cliOverrideActive)
            {
                PlayerPrefs.SetInt(PrefVSync, enabled ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public void SetTargetFrameRate(int fpsCap)
        {
            TargetFrameRate = fpsCap;
            if (!VSyncEnabled)
                Application.targetFrameRate = fpsCap;
        }

        public void SetCharacterOutline(bool enabled)
        {
            CharacterOutlineEnabled = enabled;
            if (enabled)
                Shader.DisableKeyword(KeywordOutlineOff);
            else
                Shader.EnableKeyword(KeywordOutlineOff);
        }

        public void SetResolution(int width, int height, FullScreenMode mode)
        {
            if (width >= 640 && height >= 360)
            {
                CurrentDisplayMode = mode;
                if (mode == FullScreenMode.Windowed)
                {
                    WindowedWidth = width;
                    WindowedHeight = height;
                }
                Screen.SetResolution(width, height, mode);
            }
        }

        void SyncFromActivePipeline()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
                CurrentRenderScale = urp.renderScale;
            VSyncEnabled = QualitySettings.vSyncCount > 0;
        }
    }
}
