using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ZumbiBlocks.Maps
{
    /// <summary>
    /// Water draws foam around what touches it, and for that it needs the depth of the scene. Cameras only keep the depth while
    /// there is water, so other maps do not pay for it.
    /// </summary>
    public sealed class WaterSurface : MonoBehaviour
    {
        static int active;

        void OnEnable()
        {
            if (active++ == 0) KeepDepth(true);
        }

        void OnDisable()
        {
            if (--active == 0) KeepDepth(false);
        }

        static void KeepDepth(bool value)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline) pipeline.supportsCameraDepthTexture = value;
        }
    }
}
