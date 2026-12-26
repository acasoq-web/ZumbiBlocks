using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.UI
{
    /// <summary>Options pages. They are used by the menu and by the pause window.</summary>
    static class OptionsPages
    {
        static readonly string[] keyLines =
        {
            "keys.move", "keys.sprint", "keys.jump", "keys.crouch", "keys.lean", "keys.fire", "keys.aim", "keys.reload", "keys.interact", "keys.drop",
            "keys.slots", "keys.inventory", "keys.chat"
        };

        static GameSettings Settings => ProfileStore.Current.settings;

        /// <summary>Fills an element with the first options page. Every page returns to it or to the caller.</summary>
        public static void ShowMain(VisualElement parent, Action back)
        {
            parent.Clear();
            void Return() => ShowMain(parent, back);
            parent.Add(UiKit.WideButton("options.controls", () => ShowControls(parent, Return)));
            parent.Add(UiKit.WideButton("options.sound", () => ShowSound(parent, Return)));
            parent.Add(UiKit.WideButton("options.graphics", () => ShowGraphics(parent, Return)));
            parent.Add(UiKit.WideButton("menu.back", back));
        }

        static void AddSaveAndBack(VisualElement parent, Action back) => parent.Add(UiKit.WideButton("menu.back", () =>
        {
            ProfileStore.Save();
            back();
        }));

        static void ShowControls(VisualElement parent, Action back)
        {
            parent.Clear();
            parent.Add(UiKit.SliderRow("options.sensitivity", .2f, 3, Settings.mouseSensitivity, "0.0", value => Settings.mouseSensitivity = value));
            parent.Add(UiKit.WideButton("options.keys", () => ShowKeys(parent, () => ShowControls(parent, back))));
            parent.Add(UiKit.Toggle("options.reload", () => Settings.autoReload, value => Settings.autoReload = value));
            parent.Add(UiKit.Toggle("options.holdaim", () => Settings.holdToAim, value => Settings.holdToAim = value));
            AddSaveAndBack(parent, back);
        }

        static void ShowKeys(VisualElement parent, Action back)
        {
            parent.Clear();
            var list = new VisualElement().With("key-list").AddTo(parent);
            foreach (var line in keyLines) list.Add(UiKit.Text(Texts.Get(line)));
            parent.Add(UiKit.WideButton("menu.back", back));
        }

        static void ShowSound(VisualElement parent, Action back)
        {
            parent.Clear();
            parent.Add(UiKit.SliderRow("options.volume", 0, 1, Settings.volume, "0%", value =>
            {
                Settings.volume = value;
                SettingsApplier.ApplyVolume(Settings);
            }));
            AddSaveAndBack(parent, back);
        }

        static void ShowGraphics(VisualElement parent, Action back)
        {
            parent.Clear();
            var sizes = new List<(int width, int height)>();
            foreach (var mode in Screen.resolutions)
                if (!sizes.Contains((mode.width, mode.height))) sizes.Add((mode.width, mode.height));
            var current = Settings.width > 0 ? (Settings.width, Settings.height) : (Screen.currentResolution.width, Screen.currentResolution.height);
            var size = sizes.IndexOf(current);
            if (size < 0)
            {
                sizes.Add(current);
                size = sizes.Count - 1;
            }
            var samples = new[] { 1, 2, 4, 8 };
            var (sync, sample, textures) = (Settings.verticalSync, Mathf.Max(0, Array.IndexOf(samples, Settings.antiAliasing)), Settings.textures);

            string Row(string key, string value) => $"{Texts.Get(key)}: {value}";
            parent.Add(UiKit.Picker(() => Row("options.resolution", $"{sizes[size].width} x {sizes[size].height}"), step => size = UiKit.Wrap(size + step, sizes.Count)));
            parent.Add(UiKit.Toggle("options.vsync", () => sync, value => sync = value));
            parent.Add(UiKit.Picker(() => Row("options.antialias", sample == 0 ? Texts.Get("common.off") : samples[sample] + "x"),
                step => sample = UiKit.Wrap(sample + step, samples.Length)));
            parent.Add(UiKit.Picker(() => Row("options.textures", Texts.Get("quality." + textures.ToString().ToLowerInvariant())),
                step => textures = (TextureQuality)UiKit.Wrap((int)textures + step, 3)));
            parent.Add(UiKit.WideButton("common.apply", () =>
            {
                (Settings.width, Settings.height) = sizes[size];
                (Settings.verticalSync, Settings.antiAliasing, Settings.textures) = (sync, samples[sample], textures);
                ProfileStore.Save();
                SettingsApplier.ApplyGraphics(Settings);
            }));
            parent.Add(UiKit.WideButton("menu.back", back));
        }
    }
}
