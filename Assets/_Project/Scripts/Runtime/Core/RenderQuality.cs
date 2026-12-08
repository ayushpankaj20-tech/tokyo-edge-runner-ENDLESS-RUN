using UnityEngine;
using UnityEngine.Rendering;

namespace Runner
{
    /// <summary>
    /// Graphics setting: swaps the active URP asset at runtime (PC "Quality" ↔ mobile "Performance").
    /// Unity only exposes the quality levels enabled for the current platform, so switching the
    /// pipeline asset directly is the reliable way to offer both on Windows, Android and WebGL.
    /// </summary>
    public class RenderQuality : MonoBehaviour
    {
        public static RenderQuality Instance { get; private set; }

        public RenderPipelineAsset quality;
        public RenderPipelineAsset performance;

        RenderPipelineAsset original;

        void Awake()
        {
            Instance = this;
            original = QualitySettings.renderPipeline;
            GameSettings.Load();
            GameSettings.Apply();
        }

        void OnDestroy()
        {
            // In the editor the change would otherwise stick to the project's quality settings.
            if (QualitySettings.renderPipeline != original) QualitySettings.renderPipeline = original;
            if (Instance == this) Instance = null;
        }

        public void Apply(int level)
        {
            var asset = level <= 0 ? performance : quality;
            if (asset && QualitySettings.renderPipeline != asset) QualitySettings.renderPipeline = asset;
        }
    }
}
