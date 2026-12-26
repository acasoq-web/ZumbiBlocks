using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// Extracts mods that come as zip files to a cache folder. The zip file stays where the player put it: removing it
    /// removes the mod, and replacing it updates the mod.
    /// </summary>
    class ModArchives
    {
        /// <summary>A small damaged zip file could fill the disk.</summary>
        const long LargestMod = 4L * 1024 * 1024 * 1024;
        const int MostFiles = 20_000;

        readonly string cache;

        public ModArchives(string cache) => this.cache = cache;

        public IEnumerable<string> Extract(string[] archives)
        {
            var current = archives.ToDictionary(archive => archive, archive => Path.Combine(cache, KeyOf(archive)));
            RemoveOthers(current.Values);
            foreach (var (archive, folder) in current)
            {
                if (!Directory.Exists(folder)) ExtractTo(archive, folder);
                yield return Unwrap(folder);
            }
        }

        /// <summary>Zip files often hold one folder with everything inside it.</summary>
        public static string Unwrap(string folder)
        {
            if (File.Exists(Path.Combine(folder, ModManifest.FileName))) return folder;
            var inner = Directory.GetDirectories(folder);
            return inner.Length == 1 && File.Exists(Path.Combine(inner[0], ModManifest.FileName)) ? inner[0] : folder;
        }

        /// <summary>Folder name that is easy to recognise and changes with the zip file.</summary>
        static string KeyOf(string archive)
        {
            var file = new FileInfo(archive);
            var name = Path.GetFileNameWithoutExtension(archive);
            return (name.Length > ModManifest.LongestName ? name[..ModManifest.LongestName].Trim() : name) + "-" + ModList.Short(ModList.Hash(Encoding.UTF8.GetBytes($"{file.FullName}|{file.Length}|{file.LastWriteTimeUtc.Ticks}")));
        }

        void RemoveOthers(IEnumerable<string> used)
        {
            if (!Directory.Exists(cache)) return;
            foreach (var folder in Directory.GetDirectories(cache).Except(used))
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    // Another copy of the game may be using it. It is removed next time.
                }
            }
        }

        /// <summary>A damaged zip file leaves an empty folder. It is listed as a mod without a manifest, which tells the player about it.</summary>
        static void ExtractTo(string archive, string folder)
        {
            // The mod gets its final name when it is complete, so an interrupted extraction is never used.
            var partial = folder + "-" + Guid.NewGuid().ToString("N")[..8];
            try
            {
                Directory.CreateDirectory(partial);
                using (var zip = ZipFile.OpenRead(archive)) Copy(zip, partial);
                if (Directory.Exists(folder)) Directory.Delete(partial, true);
                else Directory.Move(partial, folder);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException or ArgumentException)
            {
                Debug.LogWarning($"{Path.GetFileName(archive)} could not be extracted: {error.Message}");
                if (Directory.Exists(partial)) Directory.Delete(partial, true);
                Directory.CreateDirectory(folder);
            }
        }

        static void Copy(ZipArchive zip, string folder)
        {
            var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
            var left = LargestMod;
            var count = 0;
            var buffer = new byte[81920];
            foreach (var entry in zip.Entries)
            {
                // Folders have entries of their own.
                if (entry.Name.Length == 0) continue;
                var target = Path.GetFullPath(Path.Combine(folder, entry.FullName));
                if (!target.StartsWith(root, StringComparison.Ordinal)) throw new InvalidDataException("A file would leave the folder of the mod.");
                if (++count > MostFiles) throw new InvalidDataException("There are too many files.");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using var source = entry.Open();
                using var file = File.Create(target);
                // The size written in the zip file may be false, so the real amount is counted.
                for (int read; (read = source.Read(buffer, 0, buffer.Length)) > 0;)
                {
                    if ((left -= read) < 0) throw new InvalidDataException("The mod is too large.");
                    file.Write(buffer, 0, read);
                }
            }
        }
    }
}
