using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.UI
{
    /// <summary>Window in the middle of the editor. Only one is open at a time, and the scene waits until it closes.</summary>
    sealed class EditorWindow
    {
        static readonly (string keys, string text)[] help =
        {
            ("editor.key.look", "editor.do.look"), ("W A S D  Q E", "editor.do.move"), ("editor.key.wheel", "editor.do.wheel"), ("F", "editor.do.focus"),
            ("1  2  3", "editor.do.handles"), ("R", "editor.do.turn"), ("editor.key.arrows", "editor.do.nudge"), ("G", "editor.do.drop"),
            ("editor.key.add", "editor.do.add"), ("Alt", "editor.do.free"), ("Ctrl + C  V  D", "editor.do.copy"), ("Delete", "editor.do.delete"),
            ("Ctrl + Z  Y", "editor.do.undo"), ("Ctrl + S", "editor.do.save"), ("F5", "editor.do.play")
        };

        readonly VisualElement root;

        public bool IsOpen { get; private set; }

        public EditorWindow(VisualElement root) => this.root = root;

        VisualElement Open(string title)
        {
            root.Clear();
            root.SetVisible(true);
            IsOpen = true;
            var box = new VisualElement().With("ed-window").AddTo(root);
            box.Add(UiKit.Text(Texts.Get(title), "ed-title"));
            return box;
        }

        public void Close()
        {
            root.Clear();
            root.SetVisible(false);
            IsOpen = false;
        }

        VisualElement Buttons(VisualElement box) => new VisualElement().With("ed-buttons").AddTo(box);

        void AddClose(VisualElement box) => Buttons(box).Add(EditorKit.Text("editor.close", Close));

        // ---------------------------------------------------------------- windows

        public void ShowHelp()
        {
            var box = Open("editor.help");
            foreach (var (keys, text) in help)
            {
                var row = new VisualElement().With("ed-row").AddTo(box);
                row.Add(UiKit.Text(keys.StartsWith("editor.") ? Texts.Get(keys) : keys, "ed-keys"));
                row.Add(UiKit.Text(Texts.Get(text), "ed-help"));
            }
            AddClose(box);
        }

        public void ShowSettings(MapDocument document)
        {
            var box = Open("editor.settings");
            EditorKit.Field(EditorKit.Row(box, "editor.name"), document.Name, MapFile.LongestName, document.SetName);
            var description = EditorKit.Field(EditorKit.Row(box, "editor.description"), document.Description, MapFile.LongestDescription, document.SetDescription);
            description.multiline = true;
            description.AddToClassList("ed-long");

            var row = EditorKit.Row(box, "editor.hour");
            var own = document.Hour >= 0;
            Slider slider = null;
            var text = UiKit.Text("", "ed-hour");
            void Show()
            {
                slider.SetVisible(own);
                text.text = own ? $"{(int)document.Hour:00}:{(int)(document.Hour % 1 * 60):00}" : "";
            }
            const float noon = 12;
            row.Add(EditorKit.Picker(() => Texts.Get(own ? "editor.ownhour" : "editor.gamehour"), _ =>
            {
                own = !own;
                document.SetHour(own ? noon : -1);
                slider.SetValueWithoutNotify(noon);
                Show();
            }));
            slider = EditorKit.Slider(row, 0, 23.75f, Mathf.Max(0, document.Hour), value =>
            {
                document.SetHour(Mathf.Round(value * 4) / 4);
                Show();
            });
            row.Add(text);
            Show();
            box.Add(EditorKit.Switch("editor.hourstays", document.HourStays, document.SetHourStays));
            AddClose(box);
        }

        /// <param name="find">Selects and shows the objects of a problem.</param>
        /// <param name="play">Starts the match anyway, or null when the user only asked for the check.</param>
        public void ShowCheck(IReadOnlyList<MapProblem> problems, Action<int[]> find, Action play)
        {
            var box = Open("editor.check");
            if (problems.Count == 0) box.Add(UiKit.Text(Texts.Get("check.good"), "ed-note", "ed-good"));
            var isFatal = false;
            foreach (var problem in problems)
            {
                isFatal |= problem.IsFatal;
                var row = new VisualElement().With("ed-row").AddTo(box);
                row.Add(UiKit.Text(Texts.Get(problem.Key), "ed-help", problem.IsFatal ? "ed-bad" : "ed-warning"));
                if (problem.Ids.Length > 0)
                    row.Add(EditorKit.Text("editor.show", () =>
                    {
                        Close();
                        find(problem.Ids);
                    }));
            }
            var buttons = Buttons(box);
            if (play != null && !isFatal) buttons.Add(EditorKit.Text("editor.playanyway", play));
            buttons.Add(EditorKit.Text("editor.close", Close));
        }

        /// <summary>Asks what happens with changes that are not saved.</summary>
        public void ShowQuestion(Action save, Action discard)
        {
            var box = Open("editor.unsaved");
            var buttons = Buttons(box);
            buttons.Add(EditorKit.Text("editor.savequit", save));
            buttons.Add(EditorKit.Text("editor.discard", discard));
            buttons.Add(EditorKit.Text("editor.stay", Close));
        }

        public void ShowError(string message)
        {
            var box = Open("editor.notsaved");
            box.Add(UiKit.Text(message, "ed-note", "ed-bad"));
            AddClose(box);
        }
    }
}
