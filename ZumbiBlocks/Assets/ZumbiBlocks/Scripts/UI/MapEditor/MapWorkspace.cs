using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.UI
{
    /// <summary>Everything about the open map that is not part of its file: the scene, the selection, the current tool and the commands.</summary>
    sealed class MapWorkspace : IDisposable
    {
        /// <summary>Copied objects. They can be pasted into another map.</summary>
        static MapObject[] clipboard = Array.Empty<MapObject>();

        MapTool tool;

        public MapPieceCatalog Catalog { get; }
        public MapDocument Document { get; }
        public MapSelection Selection { get; } = new();
        public MapView View { get; }
        public EditorCamera Camera { get; }
        public SnapSettings Snap { get; } = new();
        public TransformHandles Handles { get; }
        /// <summary>Height at which the grid is drawn.</summary>
        public float GridHeight { get; set; }
        public bool ShowsGrid { get; set; } = true;
        public Func<Ray> MouseRay { get; set; }

        /// <summary>Another tool or handle is in use.</summary>
        public event Action ToolChanged;
        /// <summary>Something has to be told to the user.</summary>
        public event Action<string> Said;

        public MapTool Tool
        {
            get => tool;
            private set
            {
                tool?.Close();
                tool = value;
                ToolChanged?.Invoke();
            }
        }

        public PlaceTool Placing => tool as PlaceTool;

        public MapWorkspace(MapDocument document, MapPieceCatalog catalog, Camera camera, Material markMaterial)
        {
            (Document, Catalog) = (document, catalog);
            View = new MapView(catalog, markMaterial);
            Camera = new EditorCamera(camera);
            Handles = new TransformHandles(View, Snap, camera);
            foreach (var (id, state) in document.Objects) View.Show(id, state);
            Physics.SyncTransforms();
            GridHeight = MapView.GroundBelow(Vector3.up * MapData.Highest);
            document.Changed += OnDocumentChanged;
            Selection.Changed += FollowSelection;
            Tool = new SelectTool(this);
        }

        public void Dispose()
        {
            Document.Changed -= OnDocumentChanged;
            tool.Close();
            Camera.Look(false);
            View.Dispose();
        }

        void OnDocumentChanged(IReadOnlyList<MapDocument.Change> changes)
        {
            foreach (var change in changes) View.Show(change.id, change.after);
            Physics.SyncTransforms();
            Selection.Keep(Document.Objects.ContainsKey);
            FollowSelection();
        }

        void FollowSelection() => Handles.Follow(Selected);

        public IEnumerable<MapObject> Selected => Selection.Ids.Select(id => Document.Objects[id]);

        public void Say(string key, params object[] values) => Said?.Invoke(Core.Texts.Get(key, values));

        // ---------------------------------------------------------------- tools

        public void Select() => Tool = new SelectTool(this);

        public void Place(MapObject template)
        {
            Selection.Clear();
            Tool = new PlaceTool(this, template);
        }

        public void UseHandles(HandleMode mode)
        {
            if (tool is not SelectTool) Select();
            Handles.Mode = mode;
            ToolChanged?.Invoke();
        }

        /// <summary>Goes back one step: the unfinished movement, the tool, then the selection.</summary>
        public bool Cancel()
        {
            if (tool.Cancel()) return true;
            if (tool is not SelectTool) Select();
            else if (Selection.Count > 0) Selection.Clear();
            else return false;
            return true;
        }

        // ---------------------------------------------------------------- commands

        public void Undo() => Restore(Document.Undo);
        public void Redo() => Restore(Document.Redo);

        void Restore(Func<int[]> step)
        {
            tool.Cancel();
            var changed = step();
            if (tool is SelectTool && changed.Length > 0) Selection.Set(changed);
        }

        public void Delete()
        {
            tool.Cancel();
            Document.Remove(Selection.Ids.ToArray());
        }

        public void Copy()
        {
            if (Selection.Count > 0) clipboard = Selected.Select(entry => entry.Copy()).ToArray();
        }

        public bool CanPaste => clipboard.Length > 0;

        /// <summary>Puts the copied objects on the surface under the mouse.</summary>
        public void Paste()
        {
            // The pieces of a mod can be missing in another map.
            var known = clipboard.Where(entry => entry.kind != MapObjectKind.Piece || Catalog.Find(entry.piece) != null).ToArray();
            if (known.Length == 0 || !MapView.TryFindSurface(MouseRay(), out var point, out _)) return;
            var limits = View.LimitsOf(known);
            var lowest = known.Min(entry => entry.position.y);
            var bottom = Mathf.Min(lowest, limits.min.y) < lowest ? lowest : limits.min.y;
            var way = Snap.Ground(point) - new Vector3(limits.center.x, bottom, limits.center.z);
            way.x = Snap.Length(way.x);
            way.z = Snap.Length(way.z);
            Insert(known, way);
        }

        /// <summary>Copies the selection to the same place, ready to be moved.</summary>
        public void Duplicate() => Insert(Selected.ToArray(), Vector3.zero);

        void Insert(MapObject[] objects, Vector3 way)
        {
            if (objects.Length == 0) return;
            if (tool is not SelectTool) Select();
            tool.Cancel();
            var added = Document.Add(objects.Select(entry =>
            {
                var copy = entry.Copy();
                copy.position += way;
                TransformHandles.Tidy(copy);
                return copy;
            }).ToArray());
            if (added.Length > 0) Selection.Set(added);
            else Say("editor.full", MapData.MostObjects);
        }

        public void SelectAll()
        {
            if (tool is not SelectTool) Select();
            Selection.Set(Document.Objects.Keys);
        }

        /// <summary>Turns what is about to be placed, or the selection.</summary>
        public void Turn(int direction)
        {
            if (Placing is { } placing)
            {
                placing.Turn(direction);
                return;
            }
            if (Selection.Count == 0 || tool.Cancel()) return;
            var states = Selected.ToArray();
            var limits = View.LimitsOf(states);
            var pivot = states.Length == 1 ? states[0].position : limits.center;
            const float turn = 45;
            Document.Edit(Selection.Ids.ToArray(), state =>
            {
                TransformHandles.Turn(new[] { state }, pivot, Vector3.up, turn * direction);
                TransformHandles.Tidy(state);
            });
        }

        /// <summary>Moves the selection by one step, seen from the camera.</summary>
        public void Nudge(int side, int ahead, int rise)
        {
            if (Selection.Count == 0) return;
            // The keys follow the axis of the world that is closest to the view.
            var turn = Quaternion.Euler(0, Mathf.Round(Camera.Pose.rotation.eulerAngles.y / 90) * 90, 0);
            var step = Snap.Step > 0 ? Snap.Step : SnapSettings.Steps[1];
            var way = (turn * new Vector3(side, 0, ahead) + Vector3.up * rise) * step;
            Document.Edit(Selection.Ids.ToArray(), state =>
            {
                state.position += way;
                TransformHandles.Tidy(state);
            }, "nudge");
        }

        /// <summary>Lets each selected object fall on the surface below it.</summary>
        public void DropToGround()
        {
            var ids = Selection.Ids.ToArray();
            // The objects must not land on themselves.
            foreach (var id in ids) View.Find(id).SetActive(false);
            Physics.SyncTransforms();
            var heights = ids.ToDictionary(id => Document.Objects[id], id =>
            {
                var limits = View.LimitsOf(Document.Objects[id]);
                return MapView.GroundBelow(new Vector3(limits.center.x, limits.max.y, limits.center.z));
            });
            foreach (var id in ids) View.Find(id).SetActive(true);
            Document.Apply(ids.Select(id =>
            {
                var (before, after) = (Document.Objects[id], Document.Objects[id].Copy());
                var ground = heights[before];
                after.position.y = before.kind switch
                {
                    MapObjectKind.Piece => ground - Catalog.Find(before.piece).Sink * before.size.y,
                    MapObjectKind.Area when before.area != AreaKind.Ladder => ground + .02f,
                    _ => ground + before.position.y - View.LimitsOf(before).min.y
                };
                TransformHandles.Tidy(after);
                return new MapDocument.Change(id, before, after);
            }).ToArray());
        }

        public void Focus()
        {
            var shown = Selection.Count > 0 ? Selected : Document.Objects.Values;
            if (shown.Any()) Camera.Focus(View.LimitsOf(shown));
        }

        public void Draw(EditorMarks marks)
        {
            if (ShowsGrid) marks.Grid(GridHeight + .01f, Snap.GridStep);
            tool.Draw(marks);
        }
    }
}
