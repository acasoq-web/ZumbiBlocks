using System;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.UI
{
    /// <summary>Creates the elements shared by the menu and the match interface.</summary>
    public static class UiKit
    {
        public static T With<T>(this T element, params string[] classes) where T : VisualElement
        {
            foreach (var name in classes) element.AddToClassList(name);
            return element;
        }

        public static T AddTo<T>(this T element, VisualElement parent) where T : VisualElement
        {
            parent.Add(element);
            return element;
        }

        public static void SetVisible(this VisualElement element, bool visible) => element.EnableInClassList("hidden", !visible);

        public static Label Text(string text, params string[] classes) => new Label(text) { pickingMode = PickingMode.Ignore }.With(classes);

        /// <summary>Gives an element the size and the box of a wide button.</summary>
        static T Wide<T>(T element) where T : VisualElement
        {
            new CutCornerBox(element);
            return element.With("wide");
        }

        /// <summary>Wide button with a translated text.</summary>
        public static Button WideButton(string key, Action clicked, bool enabled = true)
        {
            var button = Wide(new Button(clicked) { text = Texts.Get(key) }).With("button");
            button.SetEnabled(enabled);
            return button;
        }

        public static Button SmallButton(string key, Action clicked, bool enabled = true) => WideButton(key, clicked, enabled).With("small");

        public static Button IconButton(string icon, Action clicked, string style = "icon-button")
        {
            var button = new Button(clicked).With(style);
            button.style.backgroundImage = UiIcons.Load(icon);
            return button;
        }

        /// <summary>Row with a value between two arrows.</summary>
        public static VisualElement Picker(Func<string> text, Action<int> step)
        {
            var row = Wide(new VisualElement());
            var value = Text(text(), "value");
            void Step(int direction)
            {
                step(direction);
                value.text = text();
            }
            row.Add(new Button(() => Step(-1)) { text = "<" }.With("arrow"));
            row.Add(value);
            row.Add(new Button(() => Step(1)) { text = ">" }.With("arrow"));
            return row;
        }

        public static VisualElement Toggle(string key, Func<bool> read, Action<bool> write) =>
            Picker(() => $"{Texts.Get(key)}: {Texts.Get(read() ? "common.on" : "common.off")}", _ => write(!read()));

        public static VisualElement Field(string key, string value, int length, Action<string> changed, bool hidden = false)
        {
            var row = Wide(new VisualElement());
            row.Add(Text(Texts.Get(key), "caption"));
            var field = new TextField { maxLength = length, value = value, isPasswordField = hidden };
            field.RegisterValueChangedCallback(change => changed(change.newValue));
            row.Add(field);
            return row;
        }

        public static VisualElement SliderRow(string key, float low, float high, float value, string format, Action<float> changed)
        {
            var row = Wide(new VisualElement());
            var number = Text("", "slider-caption");
            void Show(float current) => number.text = $"{Texts.Get(key)}: {current.ToString(format)}";
            Show(value);
            row.Add(number);
            var slider = new Slider(low, high) { value = value }.With("slider");
            slider.RegisterValueChangedCallback(change =>
            {
                Show(change.newValue);
                changed(change.newValue);
            });
            row.Add(slider);
            return row;
        }

        public static int Wrap(int value, int count) => (value % count + count) % count;
    }
}
