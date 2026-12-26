using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZumbiBlocks.Core;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.Maps
{
    /// <summary>
    /// Takes pictures of models in flat light, far away from the scene. Needs a render pipeline, so it only works after the
    /// first frame.
    /// </summary>
    public sealed class PhotoStudio : IDisposable
    {
        const int Layer = 31;
        const float LightStrength = .55f;
        static readonly Vector3 place = new(0, -5000, 0);

        readonly RenderTexture target;
        readonly GameObject holder;
        readonly Camera camera;

        public static bool IsAvailable => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        public PhotoStudio(int width, int height)
        {
            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            holder = new GameObject("Icon camera") { hideFlags = HideFlags.HideAndDontSave };
            holder.transform.SetPositionAndRotation(place, Quaternion.identity);
            camera = holder.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.cullingMask = 1 << Layer;
            camera.nearClipPlane = .01f;
            camera.targetTexture = target;
            var settings = camera.GetUniversalAdditionalCameraData();
            settings.renderPostProcessing = false;
            settings.renderShadows = false;
            var sun = new GameObject("Light") { hideFlags = HideFlags.HideAndDontSave };
            sun.transform.SetParent(holder.transform);
            sun.transform.rotation = Quaternion.Euler(35, 20, 0);
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = LightStrength;
            light.cullingMask = 1 << Layer;
        }

        public void Dispose()
        {
            AssetCleaner.Remove(holder);
            camera.targetTexture = null;
            AssetCleaner.Remove(target);
        }

        /// <summary>Draws a model as large as it fits.</summary>
        /// <param name="chooseView">Direction of the camera for a model with the given limits.</param>
        /// <param name="room">Size of the picture compared to the model.</param>
        public void Shoot(GameObject source, Func<Bounds, Quaternion> chooseView, float room, Texture2D picture)
        {
            var model = Object.Instantiate(source, place, Quaternion.identity);
            model.hideFlags = HideFlags.HideAndDontSave;
            var bounds = new Bounds();
            var parts = model.GetComponentsInChildren<Renderer>();
            for (var i = 0; i < parts.Length; i++)
            {
                parts[i].gameObject.layer = Layer;
                if (i == 0) bounds = parts[i].bounds;
                else bounds.Encapsulate(parts[i].bounds);
            }
            var view = chooseView(bounds);
            var (right, up) = (Absolute(view * Vector3.right), Absolute(view * Vector3.up));
            var (wide, high) = (Vector3.Dot(right, bounds.extents), Vector3.Dot(up, bounds.extents));
            var distance = bounds.extents.magnitude + 1;
            camera.transform.SetPositionAndRotation(bounds.center - view * Vector3.forward * distance, view);
            camera.farClipPlane = distance * 2;
            camera.orthographicSize = Mathf.Max(.01f, high, wide * target.height / target.width) * room;
            Render(camera, target, picture);
            model.SetActive(false);
            AssetCleaner.Remove(model);
        }

        static Vector3 Absolute(Vector3 value) => new(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));

        /// <summary>Copies what a camera sees to a picture of the same size as the target.</summary>
        public static void Render(Camera camera, RenderTexture target, Texture2D picture)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = previous;
        }
    }
}
