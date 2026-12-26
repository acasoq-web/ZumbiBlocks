using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using ZumbiBlocks.Maps;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.Editor
{
    /// <summary>Colours of a palette texture, read from its file.</summary>
    sealed class PaletteColors
    {
        const int Side = MaterialLibrary.PaletteSide;

        readonly Color32[] colors = new Color32[Side * Side];
        readonly Dictionary<Color32, Vector2> places = new();

        public static PaletteColors Of(Material material) => new(AssetDatabase.GetAssetPath(material.GetTexture("_BaseMap")));

        PaletteColors(string file)
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(file));
            for (var i = 0; i < colors.Length; i++)
            {
                var place = new Vector2(i % Side + .5f, i / Side + .5f) / Side;
                colors[i] = texture.GetPixelBilinear(place.x, place.y);
                places.TryAdd(colors[i], place);
            }
            Object.DestroyImmediate(texture);
        }

        /// <summary>Colour at a place of the texture.</summary>
        public Color At(Vector2 uv) => colors[(int)(uv.y * Side) * Side + (int)(uv.x * Side)];

        /// <summary>Middle of the square that has a colour.</summary>
        public Vector2 Find(Color color) => places.TryGetValue(color, out var place) ? place
            : throw new ArgumentException($"The palette has no colour {MapFile.Hex(color)}.");
    }
}
