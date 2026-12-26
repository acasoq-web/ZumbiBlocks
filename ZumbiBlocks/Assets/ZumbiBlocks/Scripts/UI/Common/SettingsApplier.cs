using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.UI
{
    /// <summary>Applies the options of the player to the engine.</summary>
    static class SettingsApplier
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyAll()
        {
            var settings = ProfileStore.Current.settings;
            ApplyVolume(settings);
            ApplyGraphics(settings);
        }

        public static void ApplyVolume(GameSettings settings) => AudioListener.volume = settings.volume;

        public static void ApplyGraphics(GameSettings settings)
        {
            QualitySettings.vSyncCount = settings.verticalSync ? 1 : 0;
            QualitySettings.globalTextureMipmapLimit = (int)TextureQuality.High - (int)settings.textures;
            // In the editor these calls would change the project's own assets and window.
            if (Application.isEditor) return;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline) pipeline.msaaSampleCount = Mathf.Max(1, settings.antiAliasing);
            ApplyWindow(settings);
        }

        static void ApplyWindow(GameSettings settings)
        {
            var desktop = Screen.currentResolution;
            var (width, height) = settings.width > 0 ? (settings.width, settings.height) : (desktop.width, desktop.height);
            Screen.SetResolution(width, height, settings.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        public static void ToggleFullscreen()
        {
            var settings = ProfileStore.Current.settings;
            settings.fullscreen = !settings.fullscreen;
            ProfileStore.Save();
            if (!Application.isEditor) ApplyWindow(settings);
        }
    }
}
