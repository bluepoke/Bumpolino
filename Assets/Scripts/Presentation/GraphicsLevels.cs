using System;
using Bumpolino.Controls;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Draws the game on this PC as its Graphics Quality says. Each level has quality settings of its own in the project, with
    /// what Unity draws. This adds what our own shaders and cameras do. What was measured for it is in ticket #71.
    /// </summary>
    public static class GraphicsLevels
    {
        static readonly int ReadsNoiseId = Shader.PropertyToID("_ReadsNoise");
        static readonly int NoiseMapId = Shader.PropertyToID("_NoiseMap");

        /// <summary>The one that is drawn now.</summary>
        public static GraphicsQuality Current { get; private set; }

        public static void Set(GameOptions options)
        {
            Current = options.GraphicsQuality;
            var level = Array.IndexOf(QualitySettings.names, Current switch
            {
                GraphicsQuality.Medium => "PC Medium",
                GraphicsQuality.Low => "PC Low",
                _ => "PC"
            });
            // The Server only has the smallest one, and draws nothing.
            if (level >= 0 && level != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(level, applyExpensiveChanges: true);
            Shader.SetGlobalTexture(NoiseMapId, Resources.Load<Texture2D>("Noise"));
            Shader.SetGlobalFloat(ReadsNoiseId, Current == GraphicsQuality.High ? 0f : 1f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SetAsRemembered() => Set(GameOptions.Load());
    }
}
