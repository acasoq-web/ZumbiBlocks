using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.UI
{
    /// <summary>
    /// Chooses objects and moves them. Pulling an object moves it over the ground. Blocks are often as large as the ground
    /// itself, so they have to be chosen before they can be pulled, and pulling from one draws a frame around other objects.
    /// </summary>
    sealed class SelectTool : MapTool
    {
        enum Action { None, Click, Move, Handle, Frame }

        static readonly Color chosenTint = new(1, .8f, .1f, .22f), chosenEdge = new(1, .85f, .15f, 1), hoverEdge = new(1, 1, 1, .6f);

        readonly Dictionary<int, MapObject> moved = new();
        Action action;
        MouseState pressed;
        Vector3 grabbed;
        List<(int id, Vector3 point)> found = new();
        bool wasChosen, canMove;
        int hovered = -1;

        public SelectTool(MapWorkspace workspace) : base(workspace) { }

        public override string Hint => "editor.hint.select";

        /// <summary>Frame that is being drawn, in pixels, or null.</summary>
        public Rect? Frame { get; private set; }

        MapSelection Selection => Workspace.Selection;
        MapDocument Document => Workspace.Document;
        TransformHandles Handles => Workspace.Handles;

        public override void Hover(MouseState mouse)
        {
            hovered = -1;
            if (Handles.Hover(mouse.position)) return;
            found = Workspace.View.FindAll(mouse.ray);
            if (found.Count > 0) hovered = found[0].id;
        }

        public override void Leave()
        {
            hovered = -1;
            Handles.Hover(new Vector2(float.MinValue, 0));
        }

        public override void Press(MouseState mouse)
        {
            Hover(mouse);
            pressed = mouse;
            moved.Clear();
            if (Handles.TryGrab(mouse.position))
            {
                action = Action.Handle;
                return;
            }
            action = Action.Click;
            wasChosen = canMove = false;
            if (mouse.adds || hovered < 0) return;
            // An object in the selection can be pulled even when another one is in front of it.
            var chosen = found.FindIndex(entry => Selection.Contains(entry.id));
            wasChosen = chosen >= 0;
            canMove = wasChosen || Document.Objects[hovered].kind != MapObjectKind.Block;
            grabbed = found[Mathf.Max(0, chosen)].point;
            if (canMove && !wasChosen) Selection.Set(hovered);
        }

        public override void Drag(MouseState mouse)
        {
            if (action == Action.Click && (mouse.position - pressed.position).magnitude * 720 / Screen.height > DragDistance) action = canMove ? Action.Move : Action.Frame;
            switch (action)
            {
                case Action.Handle:
                    if (Handles.Pull(mouse.position) is { } pulled) Preview(pulled);
                    break;
                case Action.Move:
                    Move(mouse);
                    break;
                case Action.Frame:
                    var corner = Vector2.Min(mouse.position, pressed.position);
                    Frame = new Rect(corner, Vector2.Max(mouse.position, pressed.position) - corner);
                    break;
            }
        }

        void Move(MouseState mouse)
        {
            const float farthest = 1000;
            if (!new Plane(Vector3.up, grabbed).Raycast(mouse.ray, out var distance) || distance > farthest) return;
            var ids = Selection.Ids.ToArray();
            var first = Document.Objects[ids[0]].position;
            var way = Workspace.Snap.Ground(first + mouse.ray.GetPoint(distance) - grabbed) - first;
            way.y = 0;
            Preview(ids.Select(id =>
            {
                var state = Document.Objects[id].Copy();
                state.position += way;
                TransformHandles.Tidy(state);
                return state;
            }).ToArray());
        }

        /// <summary>Shows the selected objects in another state without changing the document.</summary>
        void Preview(MapObject[] states)
        {
            var i = 0;
            foreach (var id in Selection.Ids)
            {
                moved[id] = states[i];
                Workspace.View.Show(id, states[i++]);
            }
        }

        public override void Release(MouseState mouse)
        {
            var finished = action;
            action = Action.None;
            Handles.Drop();
            if (finished is Action.Handle or Action.Move)
            {
                var changes = moved.Select(entry => new MapDocument.Change(entry.Key, Document.Objects[entry.Key], entry.Value)).ToArray();
                moved.Clear();
                Document.Apply(changes);
            }
            else if (finished == Action.Frame) ChooseInFrame();
            else if (finished == Action.Click) Click(mouse);
            Frame = null;
        }

        void Click(MouseState mouse)
        {
            if (found.Count == 0)
            {
                if (!mouse.adds) Selection.Clear();
            }
            else if (mouse.adds) Selection.Toggle(new[] { found[0].id });
            else
            {
                // Clicking the only selected object again chooses the one behind it.
                var current = wasChosen && Selection.Count == 1 ? found.FindIndex(entry => Selection.Contains(entry.id)) : -1;
                Selection.Set(found[(current + 1) % found.Count].id);
            }
        }

        /// <summary>Chooses the objects that are completely inside the frame.</summary>
        void ChooseInFrame()
        {
            if (Frame is not { } frame) return;
            var camera = Workspace.Camera.Camera;
            var inside = Document.Objects.Where(entry => IsInside(Workspace.View.LimitsOf(entry.Value), frame, camera)).Select(entry => entry.Key).ToArray();
            if (pressed.adds) Selection.Toggle(inside);
            else Selection.Set(inside);
        }

        static bool IsInside(Bounds limits, Rect frame, Camera camera)
        {
            for (var corner = 0; corner < 8; corner++)
            {
                var side = new Vector3((corner & 1) * 2 - 1, (corner >> 1 & 1) * 2 - 1, (corner >> 2) * 2 - 1);
                var point = camera.WorldToScreenPoint(limits.center + Vector3.Scale(limits.extents, side));
                if (point.z <= 0 || !frame.Contains((Vector2)point)) return false;
            }
            return true;
        }

        public override bool Cancel()
        {
            if (action == Action.None) return false;
            foreach (var id in moved.Keys) Workspace.View.Show(id, Document.Objects.GetValueOrDefault(id));
            moved.Clear();
            action = Action.None;
            Frame = null;
            Handles.Drop();
            return true;
        }

        public override void Close() => Cancel();

        public override void Draw(EditorMarks marks)
        {
            foreach (var id in Selection.Ids)
            {
                var state = moved.GetValueOrDefault(id) ?? Document.Objects[id];
                if (Workspace.View.Find(id) is { } target) marks.Tint(target, chosenTint);
                marks.Box(Workspace.View.BoxOf(state), state.position, state.Rotation, chosenEdge);
                if (state.kind == MapObjectKind.Light) marks.Reach(state);
            }
            if (action == Action.None && hovered >= 0 && !Selection.Contains(hovered) && Document.Objects.TryGetValue(hovered, out var below))
                marks.Box(Workspace.View.BoxOf(below), below.position, below.Rotation, hoverEdge);
            if (action is Action.None or Action.Handle or Action.Move) Handles.Draw(marks, Selection.Ids.Select(id => moved.GetValueOrDefault(id) ?? Document.Objects[id]).ToArray());
        }
    }
}
