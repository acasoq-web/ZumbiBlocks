using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Coloured versions of a material. Everything with the same colours shares one version, so a crowd is drawn in a few
    /// batches. The colours come from short lists, which keeps the number of versions small.
    /// </summary>
    static class TintedMaterials
    {
        static readonly int SkinColor = Shader.PropertyToID("_SkinColor");
        static readonly int ShirtColor = Shader.PropertyToID("_ShirtColor");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        static readonly Dictionary<(Material plain, Color first, Color second), Material> versions = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Watch() => GameContent.Changed += Clear;

        /// <summary>The original materials may show other pictures now, so the versions are made again.</summary>
        static void Clear()
        {
            foreach (var version in versions.Values) Object.Destroy(version);
            versions.Clear();
        }

        public static Material Body(Material plain, Color skin, Color shirt)
        {
            if (TryGet(plain, skin, shirt, out var version)) return version;
            version.SetColor(SkinColor, skin);
            version.SetColor(ShirtColor, shirt);
            return version;
        }

        public static Material Hair(Material plain, Color color)
        {
            if (!TryGet(plain, color, color, out var version)) version.SetColor(BaseColor, color);
            return version;
        }

        /// <summary>Returns false when the version was created now and still needs its colours.</summary>
        static bool TryGet(Material plain, Color first, Color second, out Material version)
        {
            var key = (plain, first, second);
            if (versions.TryGetValue(key, out version)) return true;
            version = new Material(plain) { name = plain.name, hideFlags = HideFlags.DontSave };
            versions.Add(key, version);
            return false;
        }
    }
}
