using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ZumbiBlocks.Mods
{
    /// <summary>Mods that the player puts in a folder, each one as a folder or as a zip file.</summary>
    public class FolderSource : IModSource
    {
        readonly string root;
        readonly ModArchives archives;

        public FolderSource(string root, string cache)
        {
            this.root = root;
            archives = new ModArchives(cache);
        }

        public IEnumerable<string> FindFolders()
        {
            var found = new List<string>();
            try
            {
                if (!Directory.Exists(root)) return found;
                // Folders without a manifest are listed as well, so the player learns why nothing happens.
                found.AddRange(Directory.GetDirectories(root).Select(ModArchives.Unwrap));
                found.AddRange(archives.Extract(Directory.GetFiles(root, "*.zip")));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"The mods in {root} could not be read: {error.Message}");
            }
            return found;
        }

        public long ReadStamp()
        {
            long stamp = 0;
            try
            {
                if (!Directory.Exists(root)) return stamp;
                foreach (var file in new DirectoryInfo(root).EnumerateFiles("*", SearchOption.AllDirectories))
                    // The order in which files are found does not matter.
                    stamp += HashCode.Combine(file.FullName, file.Length, file.LastWriteTimeUtc.Ticks);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The files are being copied. The next time they are read completely.
            }
            return stamp;
        }
    }
}
