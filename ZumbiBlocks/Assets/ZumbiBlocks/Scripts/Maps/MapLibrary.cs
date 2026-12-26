using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Maps
{
    /// <summary>A folder with maps.</summary>
    public readonly struct MapShelf
    {
        public readonly string folder, owner, title;
        public readonly bool canChange;

        /// <param name="owner">Identifier of the mod that has the folder, or empty for the player.</param>
        /// <param name="title">Name of the mod as it is shown.</param>
        public MapShelf(string folder, string owner, string title, bool canChange) =>
            (this.folder, this.owner, this.title, this.canChange) = (folder, owner, title, canChange);
    }

    /// <summary>The maps on this computer: those of the player and those that come with the mods in use.</summary>
    public static class MapLibrary
    {
        const string FolderName = "Maps", Pattern = "*.json";
        const int LongestFileName = 40;

        static readonly List<MapInfo> all = new();
        static readonly List<MapShelf> shelves = new();
        static bool isRead;
        static long stamp;

        /// <summary>Folder where the editor saves the maps of the player.</summary>
        public static string Folder { get; internal set; } = "";

        /// <summary>The files are read when the maps are needed for the first time.</summary>
        public static IReadOnlyList<MapInfo> All
        {
            get
            {
                if (!isRead) Read();
                return all;
            }
        }

        /// <summary>The list of maps changed.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            Changed = null;
            Folder = Path.Combine(Application.persistentDataPath, FolderName);
            shelves.Clear();
            Forget();
        }

        /// <summary>Mods can add pieces and take them away again.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Watch() => GameContent.Changed += Reload;

        static void Forget()
        {
            foreach (var map in all) map.Release();
            all.Clear();
            isRead = false;
        }

        static void Read()
        {
            isRead = true;
            stamp = ReadStamp();
            foreach (var shelf in shelves.Prepend(new MapShelf(Folder, "", "", true)))
                foreach (var file in FilesIn(shelf)) all.Add(new MapInfo(shelf, file.FullName));
        }

        static IEnumerable<FileInfo> FilesIn(MapShelf shelf)
        {
            try
            {
                return Directory.Exists(shelf.folder) ? new DirectoryInfo(shelf.folder).GetFiles(Pattern).OrderBy(file => file.Name, StringComparer.Ordinal) : Array.Empty<FileInfo>();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"The maps in {shelf.folder} could not be read: {error.Message}");
                return Array.Empty<FileInfo>();
            }
        }

        static long ReadStamp() => shelves.Prepend(new MapShelf(Folder, "", "", true)).SelectMany(FilesIn)
            .Aggregate(17L, (sum, file) => sum + HashCode.Combine(file.FullName, file.Length, file.LastWriteTimeUtc.Ticks));

        /// <summary>Sets the folders of maps that come with mods.</summary>
        public static void UseShelves(IEnumerable<MapShelf> added)
        {
            shelves.Clear();
            shelves.AddRange(added);
            Reload();
        }

        /// <summary>Reads every map again.</summary>
        public static void Reload()
        {
            Forget();
            Changed?.Invoke();
        }

        /// <summary>Reads the maps again when files were added, removed or changed since the last time.</summary>
        public static void ReloadIfChanged()
        {
            if (isRead && ReadStamp() != stamp) Reload();
        }

        public static MapInfo Find(string key) => string.IsNullOrEmpty(key) ? null : All.FirstOrDefault(map => map.Key == key);

        // ---------------------------------------------------------------- writing

        /// <summary>Saves a new map in the folder of the player and returns its path.</summary>
        public static string Create(MapData map)
        {
            var name = FileNameFrom(map.name);
            var file = Path.Combine(Folder, name + ".json");
            for (var number = 2; File.Exists(file); number++) file = Path.Combine(Folder, $"{name}-{number}.json");
            Save(file, map);
            return file;
        }

        public static void Save(string file, MapData map)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            // The old file stays whole until the new one is complete.
            var draft = file + ".new";
            File.WriteAllText(draft, MapFile.Write(map), new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(draft, file, null);
            else File.Move(draft, file);
        }

        /// <summary>Saves the picture that the lists show for a map.</summary>
        public static void SavePicture(string file, byte[] png) => File.WriteAllBytes(MapInfo.PictureOf(file), png);

        /// <summary>Makes a file name with plain characters from any text.</summary>
        internal static string FileNameFrom(string text)
        {
            // Letters lose their accents instead of being left out.
            var plain = new string(text.Normalize(NormalizationForm.FormD).Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark).ToArray());
            var name = Regex.Replace(plain.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (name.Length > LongestFileName) name = name[..LongestFileName].Trim('-');
            return name.Length > 0 ? name : "map";
        }
    }
}
