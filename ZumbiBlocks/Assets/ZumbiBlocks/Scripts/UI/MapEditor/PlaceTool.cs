using System.Linq;
using UnityEngine;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.UI
{
    /// <summary>
    /// Puts new objects on the surface under the mouse, one with every click. Blocks and areas can also be drawn from corner to
    /// corner.
    /// </summary>
    sealed class PlaceTool : MapTool
    {
        const float LampHeight = 2.5f, LampGap = .2f, WallSlope = .5f, AreaGap = .02f, AttachReach = .4f, RowWidth = .1f, KeyTurn = 45;
        static readonly Color ghostTint = new(.3f, .9f, 1, .3f), ghostEdge = new(.4f, .95f, 1, 1);

        readonly MapObject template;
        readonly MapPiece piece;
        readonly bool isLadder, canDraw;
        GameObject ghost;
        MapObject shown;
        Vector3? corner;
        MouseState pressed, last;

        public PlaceTool(MapWorkspace workspace, MapObject template) : base(workspace)
        {
            this.template = template.Copy();
            piece = workspace.Catalog.Find(template.piece);
            isLadder = template.kind == MapObjectKind.Area ? template.area == AreaKind.Ladder : piece != null && IsOnlyLadder();
            canDraw = template.kind is MapObjectKind.Block || template.kind == MapObjectKind.Area && !isLadder;
        }

        /// <summary>A building can have a ladder too, but only a ladder is about as wide as the place where it is climbed.</summary>
        bool IsOnlyLadder()
        {
            const float margin = 1.5f;
            var ladder = piece.Prefab.GetComponentInChildren<Ladder>(true);
            return ladder != null && Workspace.View.BoxOf(template).size.x < ladder.GetComponent<BoxCollider>().size.x * template.size.x * margin;
        }

        public override string Hint => canDraw ? "editor.hint.draw" : "editor.hint.place";

        /// <summary>Object that the next click creates.</summary>
        public MapObject Template => template;

        public void Turn(int direction)
        {
            template.rotation.y = Mathf.Repeat(template.rotation.y + KeyTurn * direction, 360);
            if (shown != null) Hover(last);
        }

        public override void Hover(MouseState mouse)
        {
            last = mouse;
            Show(TryPlace(mouse, out var state) ? state : null);
        }

        public override void Leave() => Show(null);

        void Show(MapObject state)
        {
            if (state == null || ghost == null || !MapBuilder.OnlyMoved(shown, state))
            {
                if (ghost != null) Object.Destroy(ghost);
                ghost = state != null ? Workspace.View.CreateGhost(state) : null;
            }
            else MapBuilder.Place(ghost.transform, state);
            shown = state;
        }

        // ---------------------------------------------------------------- place

        bool TryPlace(MouseState mouse, out MapObject state)
        {
            state = template.Copy();
            if (!MapView.TryFindSurface(mouse.ray, out var point, out var normal)) return false;
            var isWall = normal.y < WallSlope;
            if (template.kind == MapObjectKind.Light) state.position = isWall ? point + normal * LampGap : Workspace.Snap.Ground(point) + Vector3.up * LampHeight;
            else
            {
                var ground = isWall ? NextToWall(state, point, normal) : Workspace.Snap.Ground(point);
                Workspace.GridHeight = ground.y;
                state.position = OnGround(state, ground);
                if (!isWall && CanAttach && !Workspace.Snap.IsPaused) Attach(state, ground);
            }
            TransformHandles.Tidy(state);
            return true;
        }

        /// <summary>Raises an object until it stands on the ground. Foundations go below it.</summary>
        Vector3 OnGround(MapObject state, Vector3 ground)
        {
            if (piece != null) ground.y -= piece.Sink * state.size.y;
            else if (state.kind == MapObjectKind.Area && !isLadder) ground.y += AreaGap;
            else ground.y += state.size.y / 2;
            return ground;
        }

        /// <summary>Place on the ground where the object touches a wall. Ladders turn to face it.</summary>
        Vector3 NextToWall(MapObject state, Vector3 point, Vector3 normal)
        {
            var away = new Vector3(normal.x, 0, normal.z).normalized;
            if (away == Vector3.zero) away = Vector3.forward;
            if (isLadder) state.Rotation = Quaternion.LookRotation(-away);
            var box = Workspace.View.BoxOf(state);
            var toWall = state.Rotation * box.center;
            var depth = 0f;
            for (var axis = 0; axis < 3; axis++) depth += Mathf.Abs(Vector3.Dot(state.Rotation * new Vector3 { [axis] = box.extents[axis] }, away));
            var place = point + away * (depth - Vector3.Dot(toWall, away));
            // The steps only move it along the wall.
            var stepped = Workspace.Snap.Ground(place);
            place = stepped - away * Vector3.Dot(stepped - place, away);
            const float gap = .1f;
            place.y = MapView.GroundBelow(point + away * gap);
            return place;
        }

        /// <summary>Long and thin pieces, such as fences, form rows.</summary>
        bool CanAttach
        {
            get
            {
                if (piece == null) return false;
                var size = Workspace.View.BoxOf(template).size;
                return Mathf.Min(size.x, size.z) < Mathf.Max(size.x, size.z) * RowWidth && size.y < Mathf.Max(size.x, size.z);
            }
        }

        /// <summary>Continues a row of equal pieces: the ends of the new one and of a close one meet.</summary>
        void Attach(MapObject state, Vector3 point)
        {
            var box = Workspace.View.BoxOf(state);
            var alongX = box.size.x >= box.size.z;
            var length = alongX ? box.size.x : box.size.z;
            Vector3 End(MapObject target, int side)
            {
                var own = Workspace.View.BoxOf(target);
                var centre = new Vector3(own.center.x, 0, own.center.z);
                return target.Rotation * (centre + (alongX ? Vector3.right * own.extents.x : Vector3.forward * own.extents.z) * side);
            }
            var closest = length * AttachReach;
            var result = state.position;
            foreach (var other in Workspace.Document.Objects.Values)
            {
                if (other.kind != MapObjectKind.Piece || other.piece != state.piece || (other.position - point).sqrMagnitude > 4 * length * length) continue;
                for (var side = 0; side < 4; side++)
                {
                    var place = other.position + End(other, (side & 1) * 2 - 1) - End(state, (side >> 1) * 2 - 1);
                    var distance = Vector2.Distance(new Vector2(place.x, place.z), new Vector2(point.x, point.z));
                    if (distance >= closest || (place - other.position).sqrMagnitude < length * length * .1f) continue;
                    (closest, result) = (distance, place);
                }
            }
            state.position = result;
        }

        // ---------------------------------------------------------------- mouse

        public override void Press(MouseState mouse)
        {
            Hover(mouse);
            if (shown == null) return;
            if (!canDraw)
            {
                Create();
                return;
            }
            pressed = mouse;
            MapView.TryFindSurface(mouse.ray, out var point, out _);
            corner = Workspace.Snap.Ground(new Vector3(point.x, Workspace.GridHeight, point.z));
        }

        public override void Drag(MouseState mouse)
        {
            if (corner is not { } from) return;
            last = mouse;
            const float farthest = 1000;
            if ((mouse.position - pressed.position).magnitude * 720 / Screen.height <= DragDistance || !new Plane(Vector3.up, from).Raycast(mouse.ray, out var distance) || distance > farthest) return;
            var state = template.Copy();
            var turn = Quaternion.Euler(0, template.rotation.y, 0);
            var way = Quaternion.Inverse(turn) * (mouse.ray.GetPoint(distance) - from);
            var smallest = Mathf.Max(.1f, Workspace.Snap.Step);
            way.x = Side(way.x, smallest);
            way.z = Side(way.z, smallest);
            state.size = new Vector3(Mathf.Abs(way.x), template.size.y, Mathf.Abs(way.z));
            state.rotation = new Vector3(0, template.rotation.y, 0);
            state.position = OnGround(state, from + turn * new Vector3(way.x, 0, way.z) / 2);
            TransformHandles.Tidy(state);
            Show(state);
        }

        float Side(float length, float smallest) => (length < 0 ? -1 : 1) * Mathf.Max(smallest, Workspace.Snap.Length(Mathf.Abs(length)));

        public override void Release(MouseState mouse)
        {
            if (corner == null) return;
            corner = null;
            if (shown != null) Create();
        }

        /// <summary>The wheel sets the height of a block while it is drawn.</summary>
        public override bool Wheel(int steps)
        {
            if (corner == null || template.kind != MapObjectKind.Block) return false;
            var step = Workspace.Snap.Step > 0 ? Workspace.Snap.Step : SnapSettings.Steps[1];
            template.size.y = Mathf.Clamp(template.size.y + steps * step, step, MapData.Highest);
            Drag(last);
            return true;
        }

        void Create()
        {
            var added = Workspace.Document.Add(new[] { shown });
            if (added.Length == 0)
            {
                Workspace.Say("editor.full", MapData.MostObjects);
                return;
            }
            Workspace.Selection.Set(added);
        }

        public override bool Cancel()
        {
            if (corner == null) return false;
            corner = null;
            Show(null);
            return true;
        }

        public override void Close() => Show(null);

        public override void Draw(EditorMarks marks)
        {
            if (shown == null || ghost == null) return;
            marks.Tint(ghost, ghostTint);
            marks.Box(Workspace.View.BoxOf(shown), shown.position, shown.Rotation, ghostEdge);
            if (shown.kind == MapObjectKind.Light) marks.Reach(shown);
        }
    }
}
