using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// The mods installed on this computer and the ones in use. A player uses the mods that are turned on. In the match of
    /// someone else, the mods that everyone needs are those of the host.
    /// </summary>
    public static class ModLibrary
    {
        const string FolderName = "Mods";

        static readonly List<ModPackage> all = new(), active = new();
        static readonly List<ModReference> required = new();
        // Mods that nobody else needs, except for the current match.
        static readonly List<ModReference> matchMods = new();
        static ModComposition composition;
        static long stamp;

        /// <summary>Places where mods are looked for. The first copy of a mod is the one that is used.</summary>
        public static List<IModSource> Sources { get; } = new();

        /// <summary>Folder where the player puts mods.</summary>
        public static string Folder { get; private set; } = "";

        public static IReadOnlyList<ModPackage> All => all;
        public static IReadOnlyList<ModPackage> Active => active;
        /// <summary>Active mods that everyone in a match needs.</summary>
        public static IReadOnlyList<ModReference> Required => required;
        /// <summary>Equal for players whose games follow the same rules. Empty without mods.</summary>
        public static string Fingerprint { get; private set; } = "";
        /// <summary>The mods of someone else's match are in use.</summary>
        public static bool IsGuest { get; private set; }
        /// <summary>No mod is used, because the last start of the game did not work or because it was started that way.</summary>
        public static bool IsPaused { get; private set; }

        /// <summary>The list of mods or their state changed.</summary>
        public static event Action Changed;

        static List<string> TurnedOff => ProfileStore.Current.settings.modsOff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            Changed = null;
            foreach (var mod in all)
            {
                mod.Stop();
                mod.Release();
            }
            composition?.Release();
            composition = null;
            all.Clear();
            active.Clear();
            required.Clear();
            matchMods.Clear();
            Sources.Clear();
            Fingerprint = "";
            IsGuest = IsPaused = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Launch()
        {
            if (GameContent.Original == null) return;
            Folder = FolderFromCommandLine() ?? Path.Combine(Application.persistentDataPath, FolderName);
#if UNITY_EDITOR
            // Mods that are being made in the project.
            const string project = "Assets/" + FolderName;
            Sources.Add(new FolderSource(project, CacheFolder(project)));
#endif
            Sources.Add(new FolderSource(Folder, CacheFolder(Folder)));
            // Mods delivered together with the game.
            var beside = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)) ?? "", FolderName);
            if (!Application.isEditor && beside != Folder) Sources.Add(new FolderSource(beside, CacheFolder(beside)));
            Application.quitting += StopAll;
            IsPaused = StartGuard.ShouldPause();
            Reload();
            if (active.Exists(mod => mod.HasCode)) StartGuard.Finish();
            else StartGuard.Remove();
        }

        /// <summary>Place for the content of zip files. Every folder of mods has its own.</summary>
        static string CacheFolder(string folder) => Path.Combine(Application.temporaryCachePath, "ExtractedMods", ModList.Short(ModList.Hash(Encoding.UTF8.GetBytes(folder.ToLowerInvariant()))));

        /// <summary>"-mods folder" uses another folder, for example the one where a mod is being made.</summary>
        static string FolderFromCommandLine()
        {
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(arguments, "-mods");
            return index >= 0 && index + 1 < arguments.Length ? Path.GetFullPath(arguments[index + 1]) : null;
        }

        static void StopAll()
        {
            foreach (var mod in active) mod.Stop();
        }

        /// <summary>Looks for mods again. Changed ones take effect at once, the others stay as they are.</summary>
        public static void Reload()
        {
            var before = all.ToArray();
            all.Clear();
            stamp = ReadStamp();
            foreach (var source in Sources)
                foreach (var folder in source.FindFolders())
                {
                    var found = new ModPackage(folder, source);
                    var same = found.IsBroken ? null : Array.Find(before, mod => mod.Folder == folder && mod.Reference.Equals(found.Reference) && mod.Files.All.SequenceEqual(found.Files.All));
                    all.Add(same ?? found);
                }
            UseOwn(true);
            foreach (var mod in before.Where(mod => !all.Contains(mod))) mod.Release();
        }

        /// <summary>Looks for mods again when files were added, removed or changed since the last time.</summary>
        public static void ReloadIfChanged()
        {
            if (!IsGuest && ReadStamp() != stamp) Reload();
        }

        static long ReadStamp() => Sources.Aggregate(17L, (value, source) => unchecked(value * 31 + source.ReadStamp()));

        // ---------------------------------------------------------------- choice

        public static bool IsOn(ModPackage mod) => !TurnedOff.Contains(mod.Manifest.Id);

        public static void SetOn(ModPackage mod, bool on)
        {
            if (on == IsOn(mod)) return;
            if (on) TurnOn(mod.Manifest);
            else TurnedOff.Add(mod.Manifest.Id);
            ProfileStore.Save();
            UseOwn(true);
        }

        /// <summary>Turns a mod on together with the ones it needs.</summary>
        static void TurnOn(ModManifest mod)
        {
            if (!TurnedOff.Remove(mod.Id)) return;
            foreach (var needed in all.Where(other => mod.Requires.Contains(other.Manifest.Id))) TurnOn(needed.Manifest);
        }

        /// <summary>Uses the mods again after a start without them.</summary>
        public static void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;
            UseOwn(true);
        }

        /// <summary>Uses the mods that the player turned on.</summary>
        public static void UseOwn() => UseOwn(false);

        static void UseOwn(bool always)
        {
            if (!always && !IsGuest) return;
            IsGuest = false;
            matchMods.Clear();
            var chosen = new List<ModPackage>();
            foreach (var mod in all.Where(mod => !mod.IsBroken))
            {
                mod.Problem = null;
                mod.IsCopy = all.Find(other => other.Manifest.Id == mod.Manifest.Id && !other.IsBroken) != mod;
                if (mod.IsCopy) mod.Problem = new ContentException("mods.error.copy");
                else if (IsOn(mod) && !IsPaused) chosen.Add(mod);
            }
            Compose(chosen);
        }

        /// <summary>
        /// Prepares the game for a match that uses the given mods. Returns the ones that are not ready, or an empty list when the
        /// game can join. A mod that the player turned off is not ready: it never runs without being asked for. Mods of the
        /// player that nobody else needs stay on.
        /// </summary>
        public static List<ModReference> TryUse(IReadOnlyList<ModReference> wanted)
        {
            var missing = new List<ModReference>();
            if (ModList.Fingerprint(wanted) == Fingerprint) return missing;
            missing.AddRange(wanted.Where(reference => Find(reference) is not { } mod || !IsOn(mod) || IsPaused));
            if (missing.Count > 0) return missing;
            var chosen = wanted.Select(Find).ToList();
            chosen.AddRange(active.Where(mod => mod.IsClientSide && !chosen.Exists(other => other.Manifest.Id == mod.Manifest.Id)).ToArray());
            IsGuest = true;
            matchMods.Clear();
            matchMods.AddRange(wanted);
            Compose(chosen);
            if (ModList.Fingerprint(wanted) == Fingerprint) return missing;
            // A mod is installed but does not work, so the match cannot be joined.
            missing.AddRange(wanted.Where(reference => !required.Contains(reference)));
            if (missing.Count == 0) missing.AddRange(wanted);
            UseOwn();
            return missing;
        }

        /// <summary>
        /// Makes the mods whose pieces a map uses necessary for everyone in the match that this player hosts. Null stands for the
        /// map of the game, which needs none.
        /// </summary>
        public static void UseMap(MapData map)
        {
            if (IsGuest) return;
            matchMods.Clear();
            if (map != null)
                matchMods.AddRange(MapInfo.ModsOf(map).Select(id => active.Find(mod => mod.Manifest.Id == id)).Where(mod => mod != null).Select(mod => mod.Reference));
            FindRequired();
        }

        // ---------------------------------------------------------------- search

        /// <summary>The installed copy of exactly this version, or null.</summary>
        public static ModPackage Find(ModReference wanted) => all.Find(mod => mod.CanToggle && mod.Reference.Equals(wanted));

        /// <summary>An installed copy of a mod in any version, or null.</summary>
        public static ModPackage FindAnyVersion(ModReference wanted) => all.Find(mod => mod.CanToggle && mod.Manifest.Id == wanted.id);

        /// <summary>True when every one of these mods is installed and turned on.</summary>
        public static bool IsReady(IEnumerable<ModReference> wanted) => wanted.All(reference => Find(reference) is { } mod && IsOn(mod));

        // ---------------------------------------------------------------- composition

        static void Compose(List<ModPackage> chosen)
        {
            // New models start from the materials of the game, not from those changed by the mods in use until now.
            MaterialPaint.Restore();
            var (before, stopped) = (composition, active.ToList());
            var order = Sort(chosen);
            StopOthers(stopped, order);
            composition = null;
            while (order.Exists(mod => mod.HasCode))
            {
                var next = new ModComposition(GameContent.Original);
                var failed = order.Find(mod => !mod.Start() || !mod.Apply(next));
                if (failed == null)
                {
                    next.Content.Refresh();
                    composition = next;
                    break;
                }
                next.Release();
                // The mods that need the failed one stop as well.
                stopped.AddRange(order);
                order = Sort(order.Where(mod => mod != failed).ToList());
                StopOthers(stopped, order);
            }
            active.Clear();
            active.AddRange(order);
            FindRequired();
            MaterialPaint.Show(GameContent.Original.Materials, composition?.Pictures ?? new Dictionary<string, Texture2D>());
            if (composition != null || before != null) GameContent.Use(composition?.Content);
            // Nothing uses the old content anymore.
            before?.Release();
            foreach (var mod in stopped.Where(mod => !active.Contains(mod))) mod.Release();
            MapLibrary.UseShelves(active.Where(mod => mod.HasMaps).Select(mod => new MapShelf(mod.Maps, mod.Manifest.Id, mod.Manifest.Name, IsInFolder(mod))));
            DrawIcons(composition);
            Changed?.Invoke();
        }

        /// <summary>The player can change the files. Those in zip files and from stores are written by other programs.</summary>
        static bool IsInFolder(ModPackage mod) => Path.GetFullPath(mod.Folder).StartsWith(Path.GetFullPath(Folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        /// <summary>Stops mods that are not in the list, the last ones first because they can need the earlier ones.</summary>
        static void StopOthers(IEnumerable<ModPackage> running, List<ModPackage> kept)
        {
            foreach (var mod in running.Reverse().Where(mod => !kept.Contains(mod))) mod.Stop();
        }

        static void FindRequired()
        {
            var needed = new HashSet<string>();
            // The mods that others need come before them.
            foreach (var mod in Enumerable.Reverse(active))
                if (!mod.IsClientSide || matchMods.Contains(mod.Reference) || needed.Contains(mod.Manifest.Id))
                {
                    needed.Add(mod.Manifest.Id);
                    needed.UnionWith(mod.Manifest.Requires);
                }
            required.Clear();
            required.AddRange(active.Where(mod => needed.Contains(mod.Manifest.Id)).Select(mod => mod.Reference));
            Fingerprint = ModList.Fingerprint(required);
        }

        /// <summary>
        /// Order that is the same on every computer: by identifier, with the mods that another one needs before it. Mods
        /// whose needs are not met are left out.
        /// </summary>
        static List<ModPackage> Sort(List<ModPackage> chosen)
        {
            var order = new List<ModPackage>();
            var left = chosen.OrderBy(mod => mod.Manifest.Id, StringComparer.Ordinal).ToList();
            while (left.Find(mod => mod.Manifest.Requires.All(id => order.Exists(other => other.Manifest.Id == id))) is { } next)
            {
                left.Remove(next);
                order.Add(next);
            }
            foreach (var mod in left)
                mod.Problem ??= new ContentException("mods.error.needs", mod.Manifest.Requires.First(id => !order.Exists(other => other.Manifest.Id == id)));
            return order;
        }

        static async void DrawIcons(ModComposition drawn)
        {
            if (drawn == null || drawn.WithoutIcon.Count == 0 || !Application.isPlaying) return;
            await Awaitable.NextFrameAsync();
            await Awaitable.EndOfFrameAsync();
            if (drawn == composition) IconPainter.Paint(drawn.WithoutIcon);
        }
    }
}
