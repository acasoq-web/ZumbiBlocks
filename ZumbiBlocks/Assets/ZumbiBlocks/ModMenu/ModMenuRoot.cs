using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>
    /// Starts with the game in the editor and runs every part of the menu. The define constraint of this assembly keeps
    /// it out of builds. It works after the player and its camera, and before the interface of the match, which reads the
    /// final view.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class ModMenuRoot : MonoBehaviour
    {
        const string StylePath = "Assets/ZumbiBlocks/ModMenu/ModMenu.uss";
        const string ProfileName = "profile_modmenu.json";
        const float SlowMotion = .2f;

        internal static ModMenuRoot Instance { get; private set; }

        internal ModSettings Settings { get; private set; }
        internal PlayerMods Player { get; private set; }
        internal WeaponMods Weapons { get; private set; }
        internal ZombieMods Zombies { get; private set; }
        internal MatchMods Match { get; private set; }
        internal CameraMods View { get; private set; }

        ContentTweaks tweaks;
        ModWindow window;
        ModOverlay overlay;
        UIDocument document;
        PanelSettings panel;
        (Key key, string name, Action action)[] shortcuts;
        bool changedTime, interfaceHidden;
        int steppedFrame = -1;

        internal IReadOnlyList<(Key key, string name, Action action)> Shortcuts => shortcuts;

        /// <summary>The menu has its own save, so money and items of a test never reach the real one.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void UseOwnProfile()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-profile") >= 0) return;
            var folder = Application.persistentDataPath;
            var own = Path.Combine(folder, ProfileName);
            var real = Path.Combine(folder, "profile.json");
            if (!File.Exists(own) && File.Exists(real)) File.Copy(real, own);
            ProfileStore.UseFile(own);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (GameContent.Active == null) return;
            new GameObject("Mod Menu").AddComponent<ModMenuRoot>();
        }

        void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            ModTexts.Load();
            Settings = new ModSettings();
            tweaks = new ContentTweaks(Settings, GameContent.Active);
            Player = new PlayerMods(Settings);
            Weapons = new WeaponMods(Settings);
            Zombies = new ZombieMods(Settings);
            Match = new MatchMods(Settings, GameContent.Active.Match);
            View = new CameraMods(Settings);
            GameContent.Changed += FollowContent;
            shortcuts = new (Key, string, Action)[]
            {
                (Key.F1, "keys.menu", () => window?.Toggle()),
                (Key.F2, "player.god", () => Flip(ref Settings.godMode)),
                (Key.F3, "keys.ammo", () => { Flip(ref Settings.endlessMagazine); Weapons.Refill(); }),
                (Key.F4, "keys.fly", () => Flip(ref Settings.fly)),
                (Key.F5, "keys.zombie", () => Zombies.SpawnAtAim()),
                (Key.F6, "keys.kill", () => Zombies.KillAll()),
                (Key.F7, "keys.slow", () => SetTimeScale(Settings.timeScale == 1 ? SlowMotion : 1)),
                (Key.F8, "keys.camera", () => Settings.camera = (CameraMode)(((int)Settings.camera + 1) % 4)),
                (Key.F9, "view.hide", () => Flip(ref Settings.hideHud)),
                (Key.F10, "world.stoptime", () => Pause(!Settings.pausedTime)),
                (Key.F11, "keys.teleport", () => Player.TeleportToAim()),
                (Key.F12, "keys.info", () => Flip(ref Settings.showInfo))
            };
        }

        /// <summary>Mods replaced the data of the game, so the changes of this menu move to the new data.</summary>
        void FollowContent()
        {
            tweaks.Restore();
            tweaks = new ContentTweaks(Settings, GameContent.Active);
            tweaks.Apply();
            Settings.spawnKind = null;
            Match = new MatchMods(Settings, GameContent.Active.Match);
            if (window != null) window.Build();
        }

        static void Flip(ref bool value) => value = !value;

        void OnDestroy()
        {
            GameContent.Changed -= FollowContent;
            Player.StopWatching();
            tweaks.Restore();
            if (changedTime && !IsGuest) Time.timeScale = 1;
            if (panel != null) Destroy(panel);
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (document == null) CreateWindow();
            ReadShortcuts();
            Player.Update();
            Weapons.Update();
            Zombies.Update();
            Match.Update();
            ShareSpeed();
        }

        void LateUpdate()
        {
            View.LateUpdate();
            if (steppedFrame >= 0 && Time.frameCount > steppedFrame)
            {
                steppedFrame = -1;
                Time.timeScale = 0;
            }
            if (window == null) return;
            HideInterface();
            window.Update();
            overlay.Update();
        }

        void ReadShortcuts()
        {
            var keyboard = Keyboard.current;
            // The map editor uses the same keys.
            if (keyboard == null || window == null || SceneManager.GetActiveScene().name == GameSession.EditorScene) return;
            foreach (var (key, _, action) in shortcuts)
                if (keyboard[key].wasPressedThisFrame) action();
        }

        // ---------------------------------------------------------------- interface

        /// <summary>Uses a copy of the panel of the game, so fonts and scale are the same.</summary>
        void CreateWindow()
        {
            var game = FindAnyObjectByType<UIDocument>();
            if (game == null || game.panelSettings == null) return;
            panel = Instantiate(game.panelSettings);
            panel.name = "Mod Menu Panel";
            panel.sortingOrder = 1000;
            document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = panel;
            FillWindow();
        }

        /// <summary>The document replaces its elements when it is loaded again, and turns this component off and on for that.</summary>
        void OnEnable()
        {
            if (document != null && document.rootVisualElement != null) FillWindow();
        }

        void OnDisable()
        {
            if (window == null) return;
            Texts.LanguageChanged -= window.Build;
            GameInput.Unblock(this);
            window = null;
        }

        void FillWindow()
        {
            var root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.styleSheets.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            root.AddToClassList("mod-root");
            overlay = new ModOverlay(this, root);
            window = new ModWindow(this, root);
            Texts.LanguageChanged += window.Build;
        }

        void HideInterface()
        {
            var hide = Settings.hideHud && GameSession.Instance != null && GameSession.Instance.State != SessionState.Menu;
            // While hidden it repeats, because a new match brings a new interface.
            if (!hide && !interfaceHidden) return;
            interfaceHidden = hide;
            foreach (var other in FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude))
                if (other != document && other.rootVisualElement != null)
                    other.rootVisualElement.style.display = hide ? DisplayStyle.None : new StyleEnum<DisplayStyle>(StyleKeyword.Null);
        }

        internal ModWindow Window => window;

        // ---------------------------------------------------------------- time

        internal void SetTimeScale(float scale)
        {
            Settings.timeScale = scale;
            Settings.pausedTime = false;
            ApplyTime(scale);
        }

        internal void Pause(bool paused)
        {
            Settings.pausedTime = paused;
            ApplyTime(paused ? 0 : Settings.timeScale);
        }

        /// <summary>Lets the stopped game run for one frame.</summary>
        internal void StepFrame()
        {
            if (IsGuest) return;
            Pause(true);
            Time.timeScale = Settings.timeScale;
            steppedFrame = Time.frameCount;
        }

        void ApplyTime(float scale)
        {
            if (IsGuest) return;
            changedTime = true;
            steppedFrame = -1;
            Time.timeScale = scale;
        }

        /// <summary>In the match of someone else the host decides how fast the game runs.</summary>
        internal static bool IsGuest => MatchController.Instance != null && MatchController.Instance.IsSpawned && !MatchController.Instance.IsServer;

        /// <summary>The host changes the speed for everyone in the match, also after it starts another one.</summary>
        void ShareSpeed()
        {
            if (!changedTime || steppedFrame >= 0 || IsGuest) return;
            var scale = Settings.pausedTime ? 0 : Settings.timeScale;
            if (PlayerMods.IsHost) MatchController.Instance.Speed = scale;
            Time.timeScale = scale;
        }

        internal void TakePicture()
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ZumbiBlocks");
            Directory.CreateDirectory(folder);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"ZumbiBlocks {DateTime.Now:yyyy-MM-dd HH-mm-ss}.png"));
        }
    }
}
