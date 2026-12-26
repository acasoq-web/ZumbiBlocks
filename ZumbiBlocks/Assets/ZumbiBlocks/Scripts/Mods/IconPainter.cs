using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// Draws the icon of an item from its model: seen from the side, in flat light and with a dark edge, like the icons of
    /// the game. A mod only needs its own picture when it wants a different one.
    /// </summary>
    static class IconPainter
    {
        /// <summary>Twice the size of an equipment slot.</summary>
        public const int Width = 192, Height = 64;
        const int Edge = 2;

        /// <summary>Draws the icons that are still empty. Needs a render pipeline, so it runs after the first frame.</summary>
        public static void Paint(IReadOnlyList<ItemDefinition> items)
        {
            if (items.Count == 0 || !PhotoStudio.IsAvailable) return;
            using var studio = new PhotoStudio(Width, Height);
            const float room = 1 + Edge * 4f / Height;
            foreach (var item in items)
            {
                if (item == null || item.Model == null || item.Icon == null || !item.Icon.isReadable) continue;
                studio.Shoot(item.Model, ViewOf, room, item.Icon);
                AddEdge(item.Icon);
                item.Icon.Apply(false, true);
            }
        }

        /// <summary>Direction of the camera. The front of the model points to the left, like in every icon of the game.</summary>
        internal static Quaternion ViewOf(Bounds bounds)
        {
            // The side with the largest surface faces the camera.
            var front = bounds.size.z > bounds.size.x ? Vector3.forward : Vector3.right;
            // A model that stands upright, like a blade, lies on its side: the tip to the left and the edge down.
            var upright = bounds.size.y > Vector3.Dot(bounds.size, front);
            return Quaternion.LookRotation(Vector3.Cross(Vector3.up, front), upright ? -front : Vector3.up);
        }

        /// <summary>Fills the pixels around the shape with black.</summary>
        static void AddEdge(Texture2D picture)
        {
            var source = picture.GetPixels32();
            var result = new Color32[source.Length];
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                {
                    var cover = 0;
                    for (var v = Mathf.Max(0, y - Edge); v <= Mathf.Min(Height - 1, y + Edge); v++)
                        for (var u = Mathf.Max(0, x - Edge); u <= Mathf.Min(Width - 1, x + Edge); u++)
                            if ((u - x) * (u - x) + (v - y) * (v - y) <= Edge * Edge) cover = Mathf.Max(cover, source[v * Width + u].a);
                    var pixel = source[y * Width + x];
                    var strength = pixel.a / 255f;
                    result[y * Width + x] = new Color32((byte)(pixel.r * strength), (byte)(pixel.g * strength), (byte)(pixel.b * strength), (byte)Mathf.Max(cover, pixel.a));
                }
            picture.SetPixels32(result);
        }
    }
}
