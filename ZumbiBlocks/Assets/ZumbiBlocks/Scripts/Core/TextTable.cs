using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZumbiBlocks.Core
{
    /// <summary>Texts of one language that are added to a table.</summary>
    public class TextPatch
    {
        public string language;
        public Dictionary<string, string> texts;
    }

    /// <summary>Texts of a JSON file, by key and language. Missing entries fall back to the first language.</summary>
    public class TextTable
    {
        [Serializable] class Entry { public string key; public string[] text; }
        [Serializable] class Content { public string[] languages; public Entry[] entries; }

        readonly Dictionary<string, string[]> entries = new();
        readonly List<string> languages;

        public IReadOnlyList<string> Languages => languages;

        public TextTable(string json)
        {
            var content = JsonUtility.FromJson<Content>(json);
            languages = new List<string>(content.languages);
            foreach (var entry in content.entries) entries[entry.key] = entry.text;
        }

        /// <summary>Position of a language, or the first one when the file does not have it.</summary>
        public int IndexOf(string language) => Mathf.Max(0, languages.IndexOf(language));

        /// <summary>Adds texts or replaces them. A language that is not known yet is added to the list.</summary>
        public void Apply(TextPatch patch)
        {
            var index = languages.IndexOf(patch.language);
            if (index < 0)
            {
                index = languages.Count;
                languages.Add(patch.language);
            }
            foreach (var (key, value) in patch.texts)
            {
                if (!entries.TryGetValue(key, out var text)) text = new[] { value };
                if (text.Length <= index) Array.Resize(ref text, index + 1);
                text[index] = value;
                entries[key] = text;
            }
        }

        /// <summary>Text of a key, or the key itself when it is unknown.</summary>
        public string Get(string key, int language)
        {
            if (!entries.TryGetValue(key, out var text)) return key;
            var value = language < text.Length ? text[language] : "";
            return string.IsNullOrEmpty(value) ? text[0] : value;
        }
    }
}
