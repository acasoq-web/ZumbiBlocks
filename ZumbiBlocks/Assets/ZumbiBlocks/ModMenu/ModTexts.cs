using System.Globalization;
using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>Texts of the menu, in the language selected in the game.</summary>
    static class ModTexts
    {
        public const string FilePath = "Assets/ZumbiBlocks/ModMenu/ModTexts.json";

        static TextTable table;

        /// <summary>Decides how numbers are written.</summary>
        public static CultureInfo Culture => CultureInfo.GetCultureInfo(Texts.Language);

        public static void Load() => table = new TextTable(UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(FilePath).text);

        public static string Get(string key) => table.Get(key, table.IndexOf(Texts.Language));

        public static string Get(string key, params object[] values) => string.Format(Culture, Get(key), values);
    }
}
