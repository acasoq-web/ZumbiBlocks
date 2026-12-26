using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// A mod can stop the game before the menu appears, where it cannot be turned off. A note on the disk tells that the game is
    /// starting with mods. When the note of an earlier start is still there, that start failed and this one leaves the mods out.
    /// </summary>
    static class StartGuard
    {
        const string NoMods = "-nomods";
        /// <summary>A start counts as finished after this many seconds.</summary>
        const float TrialTime = 5;

        static string Note => Path.Combine(Application.persistentDataPath, "starting-with-mods");

        /// <summary>Checks the last start and begins the watch over this one.</summary>
        public static bool ShouldPause()
        {
            if (Application.isEditor) return false;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), NoMods) >= 0) return true;
            try
            {
                if (File.Exists(Note) && !IsRunning(File.ReadAllText(Note)))
                {
                    File.Delete(Note);
                    return true;
                }
                using var self = Process.GetCurrentProcess();
                Directory.CreateDirectory(Path.GetDirectoryName(Note));
                File.WriteAllText(Note, self.Id.ToString());
                Application.quitting += Remove;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"The start of the game is not watched: {error.Message}");
            }
            return false;
        }

        /// <summary>The note can belong to another copy of the game that is starting right now.</summary>
        static bool IsRunning(string id)
        {
            try
            {
                using var process = Process.GetProcessById(int.Parse(id));
                using var self = Process.GetCurrentProcess();
                return process.ProcessName == self.ProcessName && process.Id != self.Id;
            }
            catch (Exception error) when (error is ArgumentException or FormatException or OverflowException or InvalidOperationException)
            {
                return false;
            }
        }

        public static async void Finish()
        {
            await Awaitable.WaitForSecondsAsync(TrialTime);
            Remove();
        }

        public static void Remove()
        {
            try
            {
                File.Delete(Note);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"The next start of the game may leave the mods out: {error.Message}");
            }
        }
    }
}
