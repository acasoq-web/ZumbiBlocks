using UnityEngine;
using UnityEngine.Rendering.Universal;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.UI
{
    /// <summary>Takes the picture of a map that the lists show, without the marks of the editor.</summary>
    static class MapPicture
    {
        const int Width = 384, Height = 216;

        /// <summary>Returns the bytes of a PNG file, or null when nothing can be drawn.</summary>
        public static byte[] Take(Camera view)
        {
            if (!PhotoStudio.IsAvailable) return null;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var holder = new GameObject("Picture camera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = holder.AddComponent<Camera>();
            camera.enabled = false;
            camera.CopyFrom(view);
            camera.cullingMask &= ~(1 << MapView.MarkLayer);
            camera.targetTexture = target;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            PhotoStudio.Render(camera, target, picture);
            var bytes = picture.EncodeToPNG();
            camera.targetTexture = null;
            Object.Destroy(holder);
            Object.Destroy(target);
            Object.Destroy(picture);
            return bytes;
        }
    }
}
