using System;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using ZumbiBlocks.Core;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.Mods
{
    /// <summary>Description of a mod, read from its file "mod.json".</summary>
    public class ModManifest
    {
        public const string FileName = "mod.json";
        public const int LongestName = 40, LongestVersion = 16, LongestDescription = 600;

        static readonly string[] names = { "id", "name", "version", "author", "description", "requires", "clientSide" };

        public string Id { get; private set; }
        public string Name { get; private set; }
        public string Version { get; private set; }
        public string Author { get; private set; }
        public string Description { get; private set; }
        /// <summary>Identifiers of the mods that have to be loaded before this one.</summary>
        public string[] Requires { get; private set; } = Array.Empty<string>();
        /// <summary>The mod works even when the other players of a match do not have it.</summary>
        public bool IsClientSide { get; private set; }

        /// <summary>Identifiers are part of item names and of save files, so only plain characters are allowed.</summary>
        public static bool IsValidId(string id) => id != null && Regex.IsMatch(id, "^[a-z0-9][a-z0-9_-]{2,39}$");

        /// <summary>Manifest shown for a folder whose own one cannot be read.</summary>
        internal static ModManifest Unknown(string folder) => new() { Id = "", Name = Texts.Clean(folder, LongestName, "?"), Version = "", Author = "", Description = "" };

        internal static ModManifest Read(JObject source)
        {
            JsonValues.CheckNames(source, names, FileName);
            string Text(string name) => JsonValues.Text(source[name], name, FileName);
            var id = Text("id");
            if (!IsValidId(id)) throw ContentException.At(FileName, source["id"], "mods.error.id", id);
            var requires = Array.Empty<string>();
            if (source["requires"] is { } list)
            {
                if (list is not JArray array || array.Count > ModList.Limit || array.Any(item => item.Type != JTokenType.String || !IsValidId((string)item)))
                    throw ContentException.At(FileName, list, "mods.error.requires");
                requires = array.Select(item => (string)item).Distinct().ToArray();
            }
            return new ModManifest
            {
                Id = id,
                Name = Texts.Clean(Text("name"), LongestName, id),
                Version = Texts.Clean(Text("version"), LongestVersion, "1.0"),
                Author = Texts.Clean(Text("author"), LongestName),
                Description = Texts.Clean(Text("description"), LongestDescription),
                Requires = requires,
                IsClientSide = source["clientSide"] is { } side && JsonValues.Switch(side, "clientSide", FileName)
            };
        }
    }
}
