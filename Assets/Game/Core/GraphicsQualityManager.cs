using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NarutoGame.Core
{
    /// <summary>
    /// Central runtime manager for Graphics Quality (Thấp / Trung bình / Cao),
    /// Render Scale, VSync, FPS Cap, and global shader outline toggle.
    /// Reusable by Gate 6 Settings UI and automated QA benchmarks.
    /// </summary>
    public sealed class GraphicsQualityManager : MonoBehaviour
    {
        const string KeywordOutlineOff = "_LEAF_OUTLINE_OFF";

        public static GraphicsQualityManager Instance { get; private set; }

        [SerializeField] GraphicsQualityConfig config;

        public GraphicsQualityTier CurrentTier { get; private set; } = GraphicsQualityTier.Low;
        public float CurrentRenderScale { get; private set; } = 1.0f;
        public bool VSyncEnabled { get; private set; } = false;
        public int TargetFrameRate { get; private set; } = -1;
        public bool CharacterOutlineEnabled { get; private set; } = true;

        public event Action<GraphicsQualityTier> OnQualityTierChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoInitialize()
        {
            if (Instance != null) return;
            var go = new GameObject("[GraphicsQualityManager]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GraphicsQualityManager>();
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

            if (config == null)
                config = Resources.Load<GraphicsQualityConfig>("GraphicsQualityConfig");

            int currentLevel = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, 2);
            CurrentTier = (GraphicsQualityTier)currentLevel;
            SyncFromActivePipeline();
        }

        public void ApplyTier(GraphicsQualityTier tier, bool applyExpensiveChanges = true)
        {
            int idx = Mathf.Clamp((int)tier, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            QualitySettings.SetQualityLevel(idx, applyExpensiveChanges);
            CurrentTier = (GraphicsQualityTier)idx;

            var preset = config != null ? config.GetPreset(CurrentTier) : null;
            if (preset != null)
            {
                if (preset.pipelineAsset != null && QualitySettings.renderPipeline != preset.pipelineAsset)
                    QualitySettings.renderPipeline = preset.pipelineAsset;

                SetRenderScale(preset.defaultRenderScale);
                SetCharacterOutline(preset.enableCharacterOutline);
                SetVSync(preset.defaultVSync);
                QualitySettings.lodBias = preset.lodBias;
            }
            else
            {
                SyncFromActivePipeline();
            }

            OnQualityTierChanged?.Invoke(CurrentTier);
        }

        public void SetRenderScale(float scale)
        {
            CurrentRenderScale = Mathf.Clamp(scale, 0.5f, 1.0f);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
                urp.renderScale = CurrentRenderScale;
        }

        public void SetVSync(bool enabled)
        {
            VSyncEnabled = enabled;
            QualitySettings.vSyncCount = enabled ? 1 : 0;
            if (enabled)
                Application.targetFrameRate = -1;
            else
                Application.targetFrameRate = TargetFrameRate;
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
                Screen.SetResolution(width, height, mode);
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
