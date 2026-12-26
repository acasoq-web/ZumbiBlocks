using System;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.UI
{
    /// <summary>Creates the small elements of the map editor. None of the buttons takes the keyboard away from the scene.</summary>
    static class EditorKit
    {
        static Button Button(Action clicked, params string[] classes) => new Button(clicked) { focusable = false }.With(classes);

        /// <summary>Button with an icon. Its name appears below it while the mouse is over it.</summary>
        /// <param name="isAtRight">The name grows to the left, for buttons at the right edge of the screen.</param>
        public static Button Icon(string icon, string key, Action clicked, bool isAtRight = false)
        {
            var button = Button(clicked, "ed-icon");
            var picture = new VisualElement { pickingMode = PickingMode.Ignore }.With("ed-icon-picture").AddTo(button);
            picture.style.backgroundImage = UiIcons.Load(icon);
            AddTip(button, key).EnableInClassList("ed-tip--left", isAtRight);
            return button;
        }

        public static Label AddTip(VisualElement target, string key)
        {
            var tip = UiKit.Text(Texts.Get(key), "ed-tip").AddTo(target);
            tip.SetVisible(false);
            target.RegisterCallback<PointerEnterEvent>(_ => tip.SetVisible(true));
            target.RegisterCallback<PointerLeaveEvent>(_ => tip.SetVisible(false));
            return tip;
        }

        public static void Mark(this VisualElement element, bool active) => element.EnableInClassList("ed-active", active);

        public static Button Text(string key, Action clicked)
        {
            var button = Button(clicked, "ed-button");
            button.text = Texts.Get(key);
            return button;
        }

        /// <summary>Value between two small arrows.</summary>
        public static VisualElement Picker(Func<string> text, Action<int> step)
        {
            var row = new VisualElement().With("ed-picker");
            var value = UiKit.Text(text(), "ed-picker-value");
            void Step(int direction)
            {
                step(direction);
                value.text = text();
            }
            Button Arrow(string sign, int direction)
            {
                var button = Button(() => Step(direction), "ed-picker-arrow");
                button.text = sign;
                return button;
            }
            row.Add(Arrow("<", -1));
            row.Add(value);
            row.Add(Arrow(">", 1));
            return row;
        }

        public static VisualElement Switch(string key, bool value, Action<bool> changed) =>
            Picker(() => $"{Texts.Get(key)}: {Texts.Get(value ? "common.on" : "common.off")}", _ => changed(value = !value));

        public static VisualElement Row(VisualElement parent, string key)
        {
            var row = new VisualElement().With("ed-row").AddTo(parent);
            row.Add(UiKit.Text(Texts.Get(key), "ed-caption"));
            return row;
        }

        /// <summary>Number that takes effect with the enter key or when the field is left.</summary>
        public static FloatField Number(VisualElement parent, float value, float least, float most, Action<float> changed)
        {
            var field = new FloatField { value = value, isDelayed = true, formatString = "0.###" }.With("ed-number").AddTo(parent);
            field.RegisterValueChangedCallback(change =>
            {
                var limited = float.IsNaN(change.newValue) ? change.previousValue : Mathf.Clamp(change.newValue, least, most);
                field.SetValueWithoutNotify(limited);
                if (limited != change.previousValue) changed(limited);
            });
            return field;
        }

        public static TextField Field(VisualElement parent, string value, int length, Action<string> changed)
        {
            var field = new TextField { value = value, maxLength = length, isDelayed = true }.With("ed-text").AddTo(parent);
            field.RegisterValueChangedCallback(change => changed(change.newValue));
            return field;
        }

        public static Slider Slider(VisualElement parent, float least, float most, float value, Action<float> changed)
        {
            var slider = new Slider(least, most) { value = value, focusable = false }.With("ed-slider").AddTo(parent);
            slider.RegisterValueChangedCallback(change => changed(change.newValue));
            return slider;
        }
    }
}
