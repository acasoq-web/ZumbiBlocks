using System;
using System.IO;
using UnityEngine;

namespace ZumbiBlocks.Core
{
    /// <summary>Loads and saves the player profile as a file in the user's data folder.</summary>
    public static class ProfileStore
    {
        static PlayerProfile current;

        /// <summary>Items given to a new profile.</summary>
        public static string[] StartingItems = { "Glock", "PipeWrench" };

        static string path;

        static string FilePath => path ??= PathFromCommandLine() ?? Path.Combine(Application.persistentDataPath, "profile.json");

        /// <summary>Name of the file in use, different for every player of this machine.</summary>
        public static string FileName => Path.GetFileNameWithoutExtension(FilePath);

        public static event Action Changed;

        public static PlayerProfile Current => current ??= Load();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            current = null;
            path = null;
            Changed = null;
        }

        /// <summary>Changes the file and loads the profile stored in it.</summary>
        public static void UseFile(string file)
        {
            path = file;
            current = null;
            Changed?.Invoke();
        }

        /// <summary>"-profile file" lets several copies of the game run on the same machine with different players.</summary>
        static string PathFromCommandLine()
        {
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(arguments, "-profile");
            return index >= 0 && index + 1 < arguments.Length ? Path.GetFullPath(arguments[index + 1]) : null;
        }

        public static void Save()
        {
            try
            {
                // Writing to a second file first keeps the old profile intact if the write is interrupted.
                var temporary = FilePath + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(Current, true));
                if (File.Exists(FilePath)) File.Replace(temporary, FilePath, null);
                else File.Move(temporary, FilePath);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"The profile could not be saved: {error.Message}");
            }
            Changed?.Invoke();
        }

        internal static PlayerProfile Load()
        {
            PlayerProfile profile = null;
            try
            {
                if (File.Exists(FilePath)) profile = JsonUtility.FromJson<PlayerProfile>(File.ReadAllText(FilePath));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning($"The profile could not be read, a new one is used: {error.Message}");
            }
            if (profile == null || profile.version != GameVersion.SaveFormat)
            {
                profile = new PlayerProfile();
                profile.ResetProgress(StartingItems);
            }
            profile.Validate(StartingItems);
            return profile;
        }
    }
}
