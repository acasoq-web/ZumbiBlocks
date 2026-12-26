using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ZumbiBlocks.Core
{
    /// <summary>Texts of the game in the selected language.</summary>
    public static class Texts
    {
        static TextTable table;
        static int selected;

        public static IReadOnlyList<string> Languages => table != null ? table.Languages : Array.Empty<string>();
        public static string Language => table != null ? table.Languages[selected] : "";
        public static event Action LanguageChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => LanguageChanged = null;

        /// <summary>Loads the texts of a file and applies changes to them. Whoever calls this also shows the new texts.</summary>
        public static void Load(string json, string language, IEnumerable<TextPatch> patches = null)
        {
            table = new TextTable(json);
            foreach (var patch in patches ?? Array.Empty<TextPatch>()) table.Apply(patch);
            selected = table.IndexOf(language);
        }

        public static void Select(string language)
        {
            if (table == null || language == Language || !((IList<string>)table.Languages).Contains(language)) return;
            selected = table.IndexOf(language);
            LanguageChanged?.Invoke();
        }

        public static string Get(string key) => table != null ? table.Get(key, selected) : key;

        public static string Get(string key, params object[] arguments) => string.Format(Get(key), arguments);

        /// <summary>Makes a text from a file or from another player safe to show: one line, without markup and of limited length.</summary>
        public static string Clean(string text, int longest, string otherwise = "")
        {
            text = Regex.Replace(text ?? "", @"[<>\p{C}]", " ").Trim();
            if (text.Length > longest) text = text[..longest].TrimEnd();
            return text.Length > 0 ? text : otherwise;
        }
    }
}
