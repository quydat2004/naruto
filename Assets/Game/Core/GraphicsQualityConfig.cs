using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NarutoGame.Core
{
    public enum GraphicsQualityTier
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    [Serializable]
    public sealed class QualityTierPreset
    {
        public GraphicsQualityTier tier;
        public string displayNameVi;
        public string descriptionVi;
        public UniversalRenderPipelineAsset pipelineAsset;
        [Range(0.5f, 1.0f)] public float defaultRenderScale = 1.0f;
        public int msaaSamples = 1;
        public float shadowDistance = 50f;
        public int shadowCascades = 1;
        public int shadowMapResolution = 1024;
        public bool softShadows = false;
        public bool enableCharacterOutline = true;
        public bool defaultVSync = false;
        public float lodBias = 1.0f;
    }

    [CreateAssetMenu(fileName = "GraphicsQualityConfig", menuName = "Naruto/Rendering/Graphics Quality Config")]
    public sealed class GraphicsQualityConfig : ScriptableObject
    {
        public GraphicsQualityTier defaultTier = GraphicsQualityTier.Low;
        public QualityTierPreset[] presets = Array.Empty<QualityTierPreset>();

        public QualityTierPreset GetPreset(GraphicsQualityTier tier)
        {
            if (presets == null) return null;
            for (int i = 0; i < presets.Length; i++)
            {
                if (presets[i] != null && presets[i].tier == tier)
                    return presets[i];
            }
            return presets.Length > 0 ? presets[0] : null;
        }
    }
}
