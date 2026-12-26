using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.Mods
{
    /// <summary>One mod found on this computer: its files and, while it is turned on, its running code.</summary>
    public sealed class ModPackage
    {
        const string PreviewFile = "preview.png", MapFolder = "maps";

        readonly List<Mod> running = new();
        Texture2D picture;
        bool pictureLoaded;

        public string Folder { get; }
        public ModManifest Manifest { get; }
        public ModReference Reference { get; }
        public ModFiles Files { get; }
        /// <summary>Where the mod came from.</summary>
        public IModSource Source { get; }
        /// <summary>The mod brings code. The others only add maps.</summary>
        public bool HasCode { get; }
        public bool HasMaps { get; }
        /// <summary>The mod does not have to be the same for everyone in a match. Maps are sent to the players who join.</summary>
        public bool IsClientSide => Manifest.IsClientSide || !HasCode;
        /// <summary>Why the mod cannot be used, or null.</summary>
        public ContentException Problem { get; internal set; }

        /// <summary>The player can turn the mod on and off. A damaged mod or a second copy is never used.</summary>
        public bool CanToggle => !IsBroken && !IsCopy;
        /// <summary>The code of the mod is in use.</summary>
        public bool IsRunning { get; private set; }
        /// <summary>Objects of the mod that are in use.</summary>
        public IReadOnlyList<Mod> Running => running;
        /// <summary>The mod has a page with options.</summary>
        public bool HasOptions => running.Exists(mod => mod.HasOptions);

        /// <summary>The files themselves are damaged. Other problems depend on the mods that are active.</summary>
        internal bool IsBroken { get; }
        /// <summary>Another folder has the same mod and is used in its place.</summary>
        internal bool IsCopy { get; set; }
        internal Harmony Harmony { get; private set; }
        internal string Maps => Path.Combine(Folder, MapFolder);

#if UNITY_EDITOR
        /// <summary>Unity compiles the code of the mod and imports its assets.</summary>
        internal bool IsInProject => Folder.Replace('\\', '/').StartsWith("Assets/");
        /// <summary>Assemblies of a mod that is part of the project.</summary>
        internal List<string> ProjectAssemblies { get; } = new();
#endif

        public ModPackage(string folder, IModSource source = null)
        {
            Folder = folder;
            Source = source;
            Manifest = ModManifest.Unknown(Path.GetFileName(folder));
            try
            {
                Files = new ModFiles(folder);
                Manifest = ModManifest.Read(JsonValues.ReadFile(Path.Combine(folder, ModManifest.FileName), ModManifest.FileName));
                HasMaps = Files.All.Any(path => path.StartsWith(MapFolder + "/", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
                HasCode = ModLoader.AssembliesIn(this).Any();
#if UNITY_EDITOR
                foreach (var definition in Files.All.Where(path => IsInProject && path.EndsWith(".asmdef"))) ProjectAssemblies.Add((string)Newtonsoft.Json.Linq.JObject.Parse(Files.Text(definition))["name"]);
                HasCode |= ProjectAssemblies.Count > 0;
#endif
                if (!HasCode && Files.All.Any(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))) throw new ContentException("mods.error.source");
                if (!HasCode && !HasMaps) throw new ContentException("mods.error.empty");
                Reference = new ModReference { id = Manifest.Id, name = Manifest.Name, version = Manifest.Version, hash = Files.ComputeHash(PreviewFile) };
            }
            catch (ContentException problem)
            {
                Problem = problem;
                IsBroken = true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Problem = new ContentException("file.error.read", error.Message);
                IsBroken = true;
            }
        }

        /// <summary>Picture shown in the list of mods, or null.</summary>
        public Texture2D Picture
        {
            get
            {
                if (pictureLoaded || Files == null) return picture;
                pictureLoaded = true;
                try
                {
                    if (Files.Has(PreviewFile)) picture = PictureFile.Decode(Files.Bytes(PreviewFile), PreviewFile);
                }
                catch (Exception error) when (error is ContentException or IOException or UnauthorizedAccessException)
                {
                    // The mod is listed without a picture.
                }
                return picture;
            }
        }

        // ---------------------------------------------------------------- code

        /// <summary>
        /// Runs the code of the mod. The code can do anything, so any error counts as a problem of the mod and must not reach
        /// the game. Returns false in that case.
        /// </summary>
        internal bool Start()
        {
            if (IsRunning) return true;
            IsRunning = true;
            return Try(() =>
            {
                Harmony = new Harmony(Manifest.Id);
                var assemblies = ModLoader.Load(this);
                foreach (var assembly in assemblies) Harmony.PatchAll(assembly);
                foreach (var type in assemblies.SelectMany(ModLoader.TypesOf).Where(type => typeof(Mod).IsAssignableFrom(type) && !type.IsAbstract))
                {
                    var mod = (Mod)Activator.CreateInstance(type, true);
                    mod.Attach(this);
                    running.Add(mod);
                    mod.OnLoad();
                }
            });
        }

        internal bool Apply(ModComposition result) => Try(() =>
        {
            foreach (var mod in running) mod.OnContent(new ModContent(this, result));
        });

        /// <summary>Lets the mod fill its page of options. An error only leaves the page empty.</summary>
        public void ShowOptions(UnityEngine.UIElements.VisualElement page)
        {
            foreach (var mod in running.Where(mod => mod.HasOptions))
            {
                try
                {
                    mod.OnOptions(page);
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                }
            }
        }

        internal void Stop()
        {
            if (!IsRunning) return;
            IsRunning = false;
            foreach (var mod in running)
            {
                try
                {
                    mod.OnUnload();
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                }
                mod.RemoveComponents();
            }
            running.Clear();
            Harmony?.UnpatchAll(Harmony.Id);
        }

        bool Try(Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception error)
            {
                // Errors that come through reflection or through a patch hide the one that matters.
                while (error is TargetInvocationException or HarmonyException or TypeInitializationException && error.InnerException != null) error = error.InnerException;
                Problem = error as ContentException ?? new ContentException("mods.error.code", $"{error.GetType().Name}: {error.Message}");
                Debug.LogWarning($"The mod {Manifest.Id} is not used. {error}");
                return false;
            }
        }

        /// <summary>Frees the memory. Nothing may use the assets of this mod afterwards.</summary>
        internal void Release()
        {
            Files?.Release();
            if (picture != null) Core.AssetCleaner.Remove(picture);
            (picture, pictureLoaded) = (null, false);
        }

        public override string ToString() => Reference.ToString();
    }
}
