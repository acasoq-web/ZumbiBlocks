using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.UI
{
    /// <summary>Chooses a colour: from the ones that the map already uses, from a small set, with sliders or by its code.</summary>
    sealed class ColorPicker : VisualElement
    {
        const int MostUsed = 9;

        /// <summary>Colours of streets, floors, walls, wood, nature and signs.</summary>
        public static readonly string[] BlockColors =
        {
            "#202020", "#414141", "#6e6e6e", "#a8a8a8", "#e8e4da", "#7a5c3a", "#54391f", "#b08a5a", "#8c3a2c",
            "#c4622d", "#e0b23a", "#4a5e2e", "#2f4a2a", "#46483a", "#6a8f9c", "#2c4a6e", "#1f2a3a", "#c02020"
        };

        /// <summary>Colours of candles, light bulbs, street lamps, cold tubes, the moon, fires, alarms and signs.</summary>
        public static readonly string[] LampColors =
        {
            "#ff9a3c", "#ffb464", "#ffd696", "#ffe8c8", "#ffffff", "#e6f0ff", "#c4dcff", "#8fb4ff", "#5a7ab8",
            "#ff6a1e", "#ff3a20", "#ff1010", "#ffd21e", "#b4ff5a", "#3cff78", "#3ce6ff", "#3c5aff", "#c850ff"
        };

        readonly Action<Color> changed;
        readonly Slider hue, strength, light;
        readonly TextField code;
        readonly VisualElement sample;

        /// <param name="basics">Colours to start from.</param>
        /// <param name="changed">Called for every step while a slider moves.</param>
        public ColorPicker(Color color, IEnumerable<Color> used, IEnumerable<string> basics, Action<Color> changed)
        {
            this.changed = changed;
            var own = used.Distinct().Take(MostUsed).ToArray();
            if (own.Length > 0) AddSwatches(own);
            AddSwatches(basics.Select(text => ColorUtility.TryParseHtmlString(text, out var basic) ? basic : Color.white));
            hue = AddSlider("editor.hue");
            strength = AddSlider("editor.strength");
            light = AddSlider("editor.light");
            var row = EditorKit.Row(this, "editor.code");
            sample = new VisualElement().With("ed-sample").AddTo(row);
            code = EditorKit.Field(row, "", 7, ReadCode);
            Show(color);
        }

        void AddSwatches(IEnumerable<Color> colors)
        {
            var row = new VisualElement().With("ed-swatches").AddTo(this);
            foreach (var color in colors)
            {
                var swatch = new Button(() => Choose(color)) { focusable = false }.With("ed-swatch").AddTo(row);
                swatch.style.backgroundColor = color;
            }
        }

        Slider AddSlider(string key) => EditorKit.Slider(EditorKit.Row(this, key), 0, 1, 0, _ => Choose(Color.HSVToRGB(hue.value, strength.value, light.value), false));

        void Choose(Color color) => Choose(color, true);

        /// <param name="moveSliders">The sliders do not have the colour yet.</param>
        void Choose(Color color, bool moveSliders)
        {
            // Colours are saved with one byte for each part.
            color = (Color32)color;
            if (moveSliders) Show(color);
            else ShowCode(color);
            changed(color);
        }

        void ReadCode(string text)
        {
            if (!text.StartsWith("#")) text = "#" + text;
            if (text.Length == 7 && ColorUtility.TryParseHtmlString(text, out var color)) Choose(color);
            else ShowCode(sample.style.backgroundColor.value);
        }

        void Show(Color color)
        {
            Color.RGBToHSV(color, out var h, out var s, out var v);
            hue.SetValueWithoutNotify(h);
            strength.SetValueWithoutNotify(s);
            light.SetValueWithoutNotify(v);
            ShowCode(color);
        }

        void ShowCode(Color color)
        {
            code.SetValueWithoutNotify(MapFile.Hex(color));
            sample.style.backgroundColor = color;
        }
    }
}
