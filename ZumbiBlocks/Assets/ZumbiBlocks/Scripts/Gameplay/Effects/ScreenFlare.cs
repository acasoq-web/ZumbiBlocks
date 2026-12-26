using System;
using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Bright light source that also draws rings and reflections across the screen, on a line through its middle. All of
    /// them are one mesh, placed by the shader. The flare fades out while a wall covers the light or it leaves the view.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ScreenFlare : MonoBehaviour
    {
        [Serializable]
        public struct Element
        {
            [Tooltip("Area of the texture, from 0 to 1.")]
            public Rect area;
            [Tooltip("Place on the line from the light (0) through the middle of the screen (1).")]
            public float position;
            [Tooltip("Width in metres when the light is one metre away. It looks the same at any distance.")]
            public float size;
            public Color color;
            [Tooltip("Turns with the place of the light on the screen.")]
            public bool turns;
            [Tooltip("Size follows the brightness of the light.")]
            public bool grows;
        }

        const float FadeSpeed = 3;

        static readonly int strength = Shader.PropertyToID("_Strength");

        [SerializeField] internal Element[] elements = Array.Empty<Element>();

        Renderer view;
        Mesh mesh;
        MaterialPropertyBlock block;
        float shown = -1;

        void Awake()
        {
            view = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
            GetComponent<MeshFilter>().sharedMesh = mesh = CreateMesh();
        }

        void OnEnable() => Show(0);

        void OnDestroy() => Destroy(mesh);

        void LateUpdate()
        {
            var visible = GameCamera.Current != null && IsVisible(GameCamera.Current);
            Show(Mathf.MoveTowards(shown, visible ? 1 : 0, FadeSpeed * Time.deltaTime));
        }

        bool IsVisible(Camera camera)
        {
            var place = camera.WorldToViewportPoint(transform.position);
            return place.z > 0 && place.x is >= 0 and <= 1 && place.y is >= 0 and <= 1
                && !Physics.Linecast(camera.transform.position, transform.position, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        void Show(float value)
        {
            if (value == shown) return;
            shown = value;
            view.enabled = value > 0;
            block.SetFloat(strength, value);
            view.SetPropertyBlock(block);
        }

        /// <summary>One square per element. The shader reads: corner, place on the line and size; turning and growing.</summary>
        Mesh CreateMesh()
        {
            var count = elements.Length * 4;
            var corners = new Vector3[count];
            var colors = new Color[count];
            var areas = new Vector2[count];
            var places = new Vector4[count];
            var triangles = new int[elements.Length * 6];
            for (var i = 0; i < elements.Length; i++)
            {
                var element = elements[i];
                for (var k = 0; k < 4; k++)
                {
                    var corner = new Vector2(k & 1, k >> 1);
                    corners[i * 4 + k] = corner * 2 - Vector2.one;
                    colors[i * 4 + k] = element.color;
                    areas[i * 4 + k] = element.area.position + element.area.size * corner;
                    places[i * 4 + k] = new Vector4(element.position, element.size, element.turns ? 1 : 0, element.grows ? 1 : 0);
                }
                var square = new[] { 0, 2, 1, 1, 2, 3 };
                for (var k = 0; k < 6; k++) triangles[i * 6 + k] = i * 4 + square[k];
            }
            var result = new Mesh { name = "Screen Flare", vertices = corners, colors = colors, uv = areas, triangles = triangles };
            result.SetUVs(1, places);
            // The reflections reach the whole screen, wherever the light is.
            result.bounds = new Bounds(Vector3.zero, Vector3.one * 10000);
            return result;
        }
    }
}
