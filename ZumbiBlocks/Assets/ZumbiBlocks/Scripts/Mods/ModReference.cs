using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Mods
{
    /// <summary>Names one exact version of a mod. Hosts send these to the players who want to join.</summary>
    [Serializable]
    public struct ModReference : IEquatable<ModReference>
    {
        public string id, name, version;
        /// <summary>Fingerprint of the files. Two copies are the same mod only when it is equal.</summary>
        public string hash;

        public bool Equals(ModReference other) => id == other.id && hash == other.hash;
        public override bool Equals(object other) => other is ModReference reference && Equals(reference);
        public override int GetHashCode() => (id, hash).GetHashCode();
        public override string ToString() => $"{name} {version}";
    }

    /// <summary>List of mods as it travels between the players of a match.</summary>
    public static class ModList
    {
        /// <summary>Most mods that can change one match.</summary>
        public const int Limit = 64;
        const int LongestList = 32 * 1024;

        [Serializable]
        struct Content
        {
            public ModReference[] mods;
        }

        /// <summary>Short text that is equal for equal lists. Empty for an empty list.</summary>
        public static string Fingerprint(IReadOnlyList<ModReference> mods)
        {
            if (mods.Count == 0) return "";
            var text = new StringBuilder();
            foreach (var mod in mods) text.Append(mod.id).Append(' ').Append(mod.hash).Append('\n');
            return Short(Hash(Encoding.UTF8.GetBytes(text.ToString())));
        }

        internal static byte[] Hash(byte[] content)
        {
            using var sha = SHA256.Create();
            return sha.ComputeHash(content);
        }

        internal static string Short(byte[] hash) => BitConverter.ToString(hash, 0, 8).Replace("-", "").ToLowerInvariant();

        public static string Write(IReadOnlyList<ModReference> mods)
        {
            var content = new Content { mods = new ModReference[mods.Count] };
            for (var i = 0; i < mods.Count; i++) content.mods[i] = mods[i];
            return JsonUtility.ToJson(content);
        }

        /// <summary>Reads a list that came from another computer. Returns null when it is not valid.</summary>
        public static ModReference[] Read(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > LongestList) return null;
            try
            {
                return Clean(JsonUtility.FromJson<Content>(text).mods);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Checks a list that came from another computer and makes its texts safe to show.</summary>
        public static ModReference[] Clean(ModReference[] mods)
        {
            if (mods == null || mods.Length > Limit) return null;
            for (var i = 0; i < mods.Length; i++)
            {
                if (!ModManifest.IsValidId(mods[i].id) || mods[i].hash is not { Length: 16 }) return null;
                mods[i].name = Texts.Clean(mods[i].name, ModManifest.LongestName, mods[i].id);
                mods[i].version = Texts.Clean(mods[i].version, ModManifest.LongestVersion, "?");
            }
            return mods;
        }
    }
}
