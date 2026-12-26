using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>
    /// One page of the menu. Controls read their value again while the page is visible, so shortcuts and the game itself
    /// can change it too. Captions are keys of the table of texts.
    /// </summary>
    class ModPage
    {
        readonly List<Action> refresh = new();
        VisualElement section;

        public string Title { get; }
        public ScrollView Root { get; } = new(ScrollViewMode.Vertical);

        public ModPage(string title)
        {
            Title = ModTexts.Get(title);
            Root.AddToClassList("mod-page");
        }

        public void Refresh()
        {
            foreach (var action in refresh) action();
        }

        public void OnRefresh(Action action) => refresh.Add(action);

        /// <summary>Starts a group of controls. The group is grey while the condition is false.</summary>
        public ModPage Section(string title, Func<bool> available = null)
        {
            section = new VisualElement();
            section.AddToClassList("mod-section");
            var caption = new Label(ModTexts.Get(title));
            caption.AddToClassList("mod-title");
            section.Add(caption);
            Root.Add(section);
            if (available == null) return this;
            var group = section;
            refresh.Add(() => group.SetEnabled(available()));
            return this;
        }

        public ModPage Add(VisualElement element)
        {
            section.Add(element);
            return this;
        }

        public ModPage Toggle(string text, Func<bool> read, Action<bool> write, string key = "")
        {
            var button = new Button(() =>
            {
                write(!read());
                Refresh();
            });
            button.AddToClassList("mod-toggle");
            button.Add(new Label(ModTexts.Get(text)));
            if (key.Length > 0) button.Add(Mark(key, "mod-key"));
            var state = Mark("", "mod-state");
            button.Add(state);
            refresh.Add(() =>
            {
                state.text = Texts.Get(read() ? "common.on" : "common.off");
                button.EnableInClassList("mod-on", read());
            });
            return Add(button);
        }

        /// <summary>Slider with its value. The button at the end returns to the normal value.</summary>
        public ModPage Slider(string text, float low, float high, float normal, string format, Func<float> read, Action<float> write)
        {
            var row = Row();
            var caption = Mark("", "mod-caption");
            var slider = new Slider(low, high);
            void Show() => caption.text = $"{ModTexts.Get(text)}: {read().ToString(format, ModTexts.Culture)}";
            slider.RegisterValueChangedCallback(change =>
            {
                write(change.newValue);
                Show();
            });
            row.Add(caption);
            row.Add(slider);
            row.Add(SmallButton("window.normal", () =>
            {
                write(normal);
                Refresh();
            }));
            refresh.Add(() =>
            {
                slider.SetValueWithoutNotify(read());
                Show();
            });
            return Add(row);
        }

        public ModPage Buttons(params (string text, Action action)[] buttons) =>
            ButtonRow(buttons.Select(button => SmallButton(button.text, button.action)));

        /// <summary>Buttons with names that are the same in every language.</summary>
        public ModPage NamedButtons(IEnumerable<(string name, Action action)> buttons) =>
            ButtonRow(buttons.Select(button => NamedButton(button.name, button.action)));

        ModPage ButtonRow(IEnumerable<Button> buttons)
        {
            var row = Row();
            row.AddToClassList("mod-wrap");
            foreach (var button in buttons) row.Add(button);
            return Add(row);
        }

        /// <summary>Buttons of which one is chosen.</summary>
        public ModPage Choice<T>(Func<T> read, Action<T> write, params (string text, T value)[] options)
        {
            var row = Row();
            row.AddToClassList("mod-wrap");
            foreach (var (text, value) in options)
            {
                var button = SmallButton(text, () =>
                {
                    write(value);
                    Refresh();
                });
                refresh.Add(() => button.EnableInClassList("mod-on", EqualityComparer<T>.Default.Equals(read(), value)));
                row.Add(button);
            }
            return Add(row);
        }

        public ModPage Text(Func<string> read)
        {
            var label = Mark("", "mod-note");
            refresh.Add(() => label.text = read());
            return Add(label);
        }

        static VisualElement Row()
        {
            var row = new VisualElement();
            row.AddToClassList("mod-row");
            return row;
        }

        static Label Mark(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            return label;
        }

        public static Button SmallButton(string text, Action action)
        {
            var button = NamedButton(ModTexts.Get(text), action);
            button.name = text;
            return button;
        }

        static Button NamedButton(string name, Action action)
        {
            var button = new Button(action) { text = name };
            button.AddToClassList("mod-button");
            return button;
        }
    }
}
