using System.IO;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// Start of the code of a mod. The game creates every class of a mod that derives from this one. All classes marked with
    /// <see cref="HarmonyPatch"/> are applied before that and taken back when the mod is turned off.
    /// </summary>
    public abstract class Mod
    {
        ModPackage package;
        GameObject holder;

        /// <summary>Description of the mod, from its file "mod.json".</summary>
        public ModManifest Manifest => package.Manifest;
        /// <summary>Pictures, sounds, models and everything else in the folder of the mod.</summary>
        public ModFiles Files => package.Files;
        /// <summary>Changes the code of the game. Everything that is changed with it is undone when the mod is turned off.</summary>
        public Harmony Harmony => package.Harmony;

        internal void Attach(ModPackage owner) => package = owner;

        /// <summary>The mod was turned on, or the game starts with it. Also the place for events of the game.</summary>
        public virtual void OnLoad() { }

        /// <summary>
        /// Items, sounds, texts and rules are put together. This happens after <see cref="OnLoad"/>, and again whenever the list
        /// of active mods changes, always with a fresh copy of the content.
        /// </summary>
        public virtual void OnContent(ModContent content) { }

        /// <summary>The mod was turned off. Components from <see cref="AddComponent{T}"/> and patches are removed by the game.</summary>
        public virtual void OnUnload() { }

        /// <summary>Fills the page with the options of the mod. The menu shows a button for it when this method is overridden.</summary>
        public virtual void OnOptions(VisualElement page) { }

        internal bool HasOptions => GetType().GetMethod(nameof(OnOptions), new[] { typeof(VisualElement) })?.DeclaringType != typeof(Mod);

        /// <summary>Adds a component that stays in every scene until the mod is turned off.</summary>
        public T AddComponent<T>() where T : Component
        {
            if (holder == null)
            {
                holder = new GameObject(Manifest.Name);
                Object.DontDestroyOnLoad(holder);
            }
            return holder.AddComponent<T>();
        }

        internal void RemoveComponents()
        {
            if (holder != null) Object.Destroy(holder);
            holder = null;
        }

        // ---------------------------------------------------------------- options

        string OptionsFile => Path.Combine(Application.persistentDataPath, "ModOptions", Manifest.Id + ".json");

        /// <summary>Reads the options that the player chose for this mod, or new ones at the first time.</summary>
        /// <typeparam name="T">Class marked as serializable, with public fields.</typeparam>
        public T LoadOptions<T>() where T : class, new()
        {
            var options = new T();
            try
            {
                if (File.Exists(OptionsFile)) JsonUtility.FromJsonOverwrite(File.ReadAllText(OptionsFile), options);
            }
            catch (System.Exception error) when (error is IOException or System.UnauthorizedAccessException or System.ArgumentException)
            {
                Debug.LogWarning($"The options of {Manifest.Name} could not be read: {error.Message}");
            }
            return options;
        }

        public void SaveOptions<T>(T options) where T : class
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OptionsFile));
            File.WriteAllText(OptionsFile, JsonUtility.ToJson(options, true));
        }
    }
}
