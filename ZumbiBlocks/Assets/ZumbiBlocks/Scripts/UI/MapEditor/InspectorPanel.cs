using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.UI
{
    /// <summary>Shows the values of the selected objects at the right side of the screen and changes them.</summary>
    sealed class InspectorPanel : IDisposable
    {
        const string ColorMotion = "color", SoftnessMotion = "softness";

        readonly VisualElement root;
        readonly MapWorkspace workspace;
        bool isStale;
        /// <summary>The panel changes the document itself, so it already shows the new values.</summary>
        bool isEditing;

        public InspectorPanel(VisualElement root, MapWorkspace workspace)
        {
            (this.root, this.workspace) = (root, workspace);
            workspace.Selection.Changed += OnSelectionChanged;
            workspace.Document.Changed += OnDocumentChanged;
            Build();
        }

        public void Dispose()
        {
            workspace.Selection.Changed -= OnSelectionChanged;
            workspace.Document.Changed -= OnDocumentChanged;
        }

        void OnSelectionChanged() => isStale = true;
        void OnDocumentChanged(IReadOnlyList<MapDocument.Change> _) => isStale |= !isEditing;

        public void Update()
        {
            if (isStale) Build();
        }

        void Edit(Action<MapObject> edit, string motion = null)
        {
            isEditing = true;
            workspace.Document.Edit(workspace.Selection.Ids.ToArray(), state =>
            {
                edit(state);
                TransformHandles.Tidy(state);
            }, motion);
            isEditing = false;
        }

        void Build()
        {
            isStale = false;
            root.Clear();
            var objects = workspace.Selected.ToArray();
            root.SetVisible(objects.Length > 0);
            if (objects.Length == 0) return;
            root.Add(UiKit.Text(objects.Length == 1 ? PieceNames.Of(objects[0], workspace.Catalog) : Texts.Get("editor.count", objects.Length), "ed-title"));
            var first = objects[0];
            var content = new ScrollView { mouseWheelScrollSize = 60 }.With("ed-scroll").AddTo(root);
            if (objects.Length == 1) BuildPlace(content, first);
            if (objects.All(entry => entry.kind == MapObjectKind.Piece && workspace.Catalog.Find(entry.piece).CanPaint)) BuildPaint(content, first);
            if (objects.All(entry => entry.kind == MapObjectKind.Block)) BuildBlock(content, first);
            if (objects.All(entry => entry.kind == MapObjectKind.Light)) BuildLight(content, first);
            if (first.kind == MapObjectKind.Area && objects.All(entry => entry.kind == MapObjectKind.Area && entry.area == first.area)) content.Add(UiKit.Text(Texts.Get("editor.about." + first.area), "ed-note"));
            BuildCommands();
        }

        void BuildPlace(VisualElement parent, MapObject target)
        {
            var place = EditorKit.Row(parent, "editor.position");
            for (var axis = 0; axis < 3; axis++)
            {
                var index = axis;
                var (least, most) = axis == 1 ? (MapData.Lowest, MapData.Highest) : (-MapData.Reach, MapData.Reach);
                EditorKit.Number(place, target.position[axis], least, most, value => Edit(state => state.position[index] = value));
            }
            if (!target.HasDirection) return;
            var turn = EditorKit.Row(parent, "editor.rotation");
            if (target.kind == MapObjectKind.Area) EditorKit.Number(turn, target.rotation.y, -360, 360, value => Edit(state => state.rotation.y = value));
            else
                for (var axis = 0; axis < 3; axis++)
                {
                    var index = axis;
                    EditorKit.Number(turn, target.rotation[axis], -360, 360, value => Edit(state => state.rotation[index] = value));
                }
            if (target.kind == MapObjectKind.Light) return;
            var size = EditorKit.Row(parent, target.kind == MapObjectKind.Piece ? "editor.scale" : "editor.size");
            for (var axis = 0; axis < 3; axis++)
            {
                // Areas on the ground have no height.
                if (axis == 1 && target.kind == MapObjectKind.Area && target.area != AreaKind.Ladder) continue;
                var index = axis;
                EditorKit.Number(size, target.size[axis], MapData.Smallest, MapData.Largest, value => Edit(state => state.size[index] = value));
            }
        }

        void BuildPaint(VisualElement parent, MapObject first)
        {
            var paint = first.paint;
            var count = workspace.Catalog.Paints.Count;
            parent.Add(EditorKit.Picker(() => Texts.Get("editor.paint", paint + 1), step =>
            {
                paint = UiKit.Wrap(paint + step, count);
                Edit(state => state.paint = paint);
            }));
        }

        void BuildBlock(VisualElement parent, MapObject first)
        {
            var (shape, surface) = (first.shape, first.surface);
            var shapes = (BlockShape[])Enum.GetValues(typeof(BlockShape));
            parent.Add(EditorKit.Picker(() => Texts.Get("block." + shape), step =>
            {
                shape = shapes[UiKit.Wrap((int)shape + step, shapes.Length)];
                Edit(state => state.shape = shape);
            }));
            var surfaces = MapFile.Surfaces.ToList();
            parent.Add(EditorKit.Picker(() => Texts.Get("surface." + surface), step =>
            {
                surface = surfaces[UiKit.Wrap(surfaces.IndexOf(surface) + step, surfaces.Count)];
                Edit(state => state.surface = surface);
            }));
            AddColor(parent, first, MapObjectKind.Block);
        }

        void BuildLight(VisualElement parent, MapObject first)
        {
            var (shape, effect) = (first.light, first.effect);
            parent.Add(EditorKit.Picker(() => Texts.Get("lamp." + shape), _ =>
            {
                shape = shape == LampShape.Point ? LampShape.Cone : LampShape.Point;
                Edit(state =>
                {
                    state.light = shape;
                    if (shape == LampShape.Cone && state.rotation == Vector3.zero) state.rotation = PiecePanel.Downwards;
                });
                // Each shape has other values.
                isStale = true;
            }));
            var effects = (LampEffect[])Enum.GetValues(typeof(LampEffect));
            parent.Add(EditorKit.Picker(() => Texts.Get("lamp.effect." + effect), step =>
            {
                effect = effects[UiKit.Wrap((int)effect + step, effects.Length)];
                Edit(state => state.effect = effect);
            }));
            if (shape == LampShape.Cone)
            {
                EditorKit.Number(EditorKit.Row(parent, "editor.cone"), first.cone, MapFile.NarrowestCone, MapFile.WidestCone, value => Edit(state => state.cone = value));
                EditorKit.Slider(EditorKit.Row(parent, "editor.softness"), 0, 1, first.softness, value => Edit(state => state.softness = value, SoftnessMotion));
            }
            EditorKit.Number(EditorKit.Row(parent, "editor.range"), first.range, .1f, MapFile.LongestRange, value => Edit(state => state.range = value));
            EditorKit.Number(EditorKit.Row(parent, "editor.power"), first.strength, 0, MapFile.StrongestLight, value => Edit(state => state.strength = value));
            parent.Add(EditorKit.Switch("editor.nightonly", first.nightOnly, value => Edit(state => state.nightOnly = value)));
            AddColor(parent, first, MapObjectKind.Light);
        }

        void AddColor(VisualElement parent, MapObject first, MapObjectKind kind)
        {
            IEnumerable<Color> used = workspace.Document.Objects.Values.Where(entry => entry.kind == kind).GroupBy(entry => entry.color).OrderByDescending(group => group.Count()).Select(group => group.Key);
            parent.Add(new ColorPicker(first.color, used, kind == MapObjectKind.Light ? ColorPicker.LampColors : ColorPicker.BlockColors, color => Edit(state => state.color = color, ColorMotion)));
        }

        void BuildCommands()
        {
            var row = new VisualElement().With("ed-commands").AddTo(root);
            row.Add(EditorKit.Icon("Copy", "editor.duplicate", workspace.Duplicate));
            row.Add(EditorKit.Icon("Drop", "editor.drop", workspace.DropToGround));
            row.Add(EditorKit.Icon("Focus", "editor.focus", workspace.Focus));
            row.Add(EditorKit.Icon("Trash", "editor.delete", workspace.Delete));
        }
    }
}
