using System;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.UI
{
    /// <summary>Row of tools at the top of the map editor.</summary>
    sealed class EditorBar
    {
        static readonly (HandleMode mode, string icon, string key)[] modes =
        {
            (HandleMode.Move, "Move", "editor.move"), (HandleMode.Turn, "Turn", "editor.turn"), (HandleMode.Size, "Size", "editor.resize")
        };

        readonly MapEditorController editor;
        readonly Button undo, redo, save, grid, walkable, night, marks;
        readonly Button[] handles = new Button[modes.Length];
        readonly Label name;

        public EditorBar(VisualElement root, MapEditorController editor)
        {
            this.editor = editor;
            var workspace = editor.Workspace;
            root.Add(EditorKit.Icon("Exit", "editor.exit", editor.Exit));
            root.Add(save = EditorKit.Icon("Save", "editor.save", () => editor.Save()));
            root.Add(name = UiKit.Text("", "ed-name"));
            Space(root);
            root.Add(undo = EditorKit.Icon("Undo", "editor.undo", workspace.Undo));
            root.Add(redo = EditorKit.Icon("Redo", "editor.redo", workspace.Redo));
            Space(root);
            for (var i = 0; i < modes.Length; i++)
            {
                var (mode, icon, key) = modes[i];
                root.Add(handles[i] = EditorKit.Icon(icon, key, () => workspace.UseHandles(mode)));
            }
            Space(root);
            var snap = workspace.Snap;
            root.Add(WithTip(EditorKit.Picker(() => snap.StepIndex == 0 ? Texts.Get("editor.free") : SnapSettings.Steps[snap.StepIndex].ToString("0.##") + " m",
                step => snap.StepIndex = UiKit.Wrap(snap.StepIndex + step, SnapSettings.Steps.Length)), "editor.step"));
            root.Add(WithTip(EditorKit.Picker(() => snap.AngleIndex == 0 ? Texts.Get("editor.free") : SnapSettings.Angles[snap.AngleIndex] + "°",
                step => snap.AngleIndex = UiKit.Wrap(snap.AngleIndex + step, SnapSettings.Angles.Length)), "editor.angle"));
            Space(root);
            root.Add(grid = EditorKit.Icon("Grid", "editor.grid", () => editor.ShowGrid(!workspace.ShowsGrid)));
            root.Add(marks = EditorKit.Icon("Visibility", "editor.marks", () => editor.ShowMarks(!editor.ShowsMarks)));
            root.Add(walkable = EditorKit.Icon("Walk", "editor.walkable", () => editor.ShowWalkable(!editor.ShowsWalkable)));
            root.Add(night = EditorKit.Icon("Night", "editor.night", () => editor.ShowNight(!editor.ShowsNight)));
            root.Add(new VisualElement { pickingMode = PickingMode.Ignore }.With("ed-fill"));
            root.Add(EditorKit.Icon("Settings", "editor.settings", editor.OpenSettings, true));
            root.Add(EditorKit.Icon("Check", "editor.check", editor.Check, true));
            root.Add(EditorKit.Icon("Help", "editor.help", editor.OpenHelp, true));
            root.Add(EditorKit.Icon("Play", "editor.play", editor.Play, true).With("ed-play"));
            Refresh();
        }

        static void Space(VisualElement root) => root.Add(new VisualElement { pickingMode = PickingMode.Ignore }.With("ed-space"));

        static VisualElement WithTip(VisualElement element, string key)
        {
            EditorKit.AddTip(element, key);
            return element;
        }

        public void Refresh()
        {
            var workspace = editor.Workspace;
            var document = workspace.Document;
            name.text = document.Name + (document.IsChanged ? " *" : "");
            save.SetEnabled(document.IsChanged || document.File == null);
            undo.SetEnabled(document.CanUndo);
            redo.SetEnabled(document.CanRedo);
            for (var i = 0; i < modes.Length; i++) handles[i].Mark(workspace.Placing == null && workspace.Handles.Mode == modes[i].mode);
            grid.Mark(workspace.ShowsGrid);
            marks.Mark(editor.ShowsMarks);
            walkable.Mark(editor.ShowsWalkable);
            night.Mark(editor.ShowsNight);
        }
    }
}
