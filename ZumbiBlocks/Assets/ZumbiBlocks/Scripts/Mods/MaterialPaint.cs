using System.Collections.Generic;
using UnityEngine;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// Shows other pictures on the shared materials of the game. The scenes use these materials directly, so the materials
    /// themselves are changed, and they get their own pictures back when the mod is turned off or the game closes.
    /// </summary>
    static class MaterialPaint
    {
        static readonly List<(Material material, string property, Texture2D original)> changes = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            Restore();
            Application.quitting -= Restore;
            Application.quitting += Restore;
        }

        public static IEnumerable<(string property, Texture2D texture)> TexturesOf(Material material)
        {
            foreach (var property in material.GetTexturePropertyNames())
                if (material.GetTexture(property) is Texture2D texture && texture != null) yield return (property, texture);
        }

        public static void Show(Material[] materials, IReadOnlyDictionary<string, Texture2D> pictures)
        {
            Restore();
            if (pictures.Count == 0) return;
            foreach (var material in materials)
                foreach (var (property, texture) in new List<(string, Texture2D)>(TexturesOf(material)))
                {
                    if (!pictures.TryGetValue(texture.name, out var picture)) continue;
                    changes.Add((material, property, texture));
                    material.SetTexture(property, picture);
                }
        }

        public static void Restore()
        {
            foreach (var (material, property, original) in changes)
                if (material != null) material.SetTexture(property, original);
            changes.Clear();
        }
    }
}
