using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.UI
{
    enum HandleMode { Move, Turn, Size }

    /// <summary>
    /// Arrows, rings and cubes around the selected objects. Pulling one of them moves, turns or resizes the objects. They are
    /// only previewed until the mouse is released, so the whole movement is one change of the document.
    /// </summary>
    sealed class TransformHandles
    {
        const float ScreenSize = .16f, GrabDistance = 12, CubeSize = .13f, SmallestScale = .05f;
        const int RingChecks = 48;

        static readonly Color[] axisColors = { new(1, .25f, .2f, .95f), new(.35f, 1, .25f, .95f), new(.3f, .5f, 1, .95f) };
        static readonly Color evenColor = new(1, 1, 1, .95f), activeColor = new(1, .92f, .1f, 1);

        /// <summary>One handle: an axis, or all of them at once. A side of a block also has a sign.</summary>
        readonly struct Part : IEquatable<Part>
        {
            public const int Even = 3;
            public readonly int axis, sign;

            public Part(int axis, int sign) => (this.axis, this.sign) = (axis, sign);

            public bool Equals(Part other) => axis == other.axis && sign == other.sign;
        }

        readonly MapView view;
        readonly SnapSettings snap;
        readonly Camera camera;

        MapObject[] targets = Array.Empty<MapObject>();
        Vector3 pivot;
        Part? hovered, held;
        float start;
        Vector3 startDirection;

        public HandleMode Mode { get; set; }
        public bool IsHeld => held != null;

        public TransformHandles(MapView view, SnapSettings snap, Camera camera) => (this.view, this.snap, this.camera) = (view, snap, camera);

        /// <summary>Sets the objects that the handles belong to.</summary>
        public void Follow(IEnumerable<MapObject> objects)
        {
            if (IsHeld) return;
            targets = objects.ToArray();
            if (targets.Length == 0) return;
            if (targets.Length == 1)
            {
                pivot = targets[0].position;
                return;
            }
            var limits = view.LimitsOf(targets);
            pivot = new Vector3(limits.center.x, limits.min.y, limits.center.z);
        }

        MapObject Only => targets.Length == 1 ? targets[0] : null;
        /// <summary>Blocks and areas have one handle on each side.</summary>
        bool HasSides => Only is { kind: MapObjectKind.Block or MapObjectKind.Area };

        float Reach => Vector3.Dot(pivot - camera.transform.position, camera.transform.forward) * 2 * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * ScreenSize;

        IEnumerable<Part> Parts()
        {
            if (targets.Length == 0) yield break;
            if (Mode == HandleMode.Turn)
            {
                if (targets.All(target => !target.HasDirection)) yield break;
                // Areas lie on the ground and ladders stand upright.
                var upright = targets.Any(target => target.kind == MapObjectKind.Area);
                for (var axis = 0; axis < 3; axis++)
                    if (axis == 1 || !upright) yield return new Part(axis, 1);
                yield break;
            }
            if (Mode == HandleMode.Size && HasSides)
            {
                for (var axis = 0; axis < 3; axis++)
                {
                    if (axis == 1 && Only.kind == MapObjectKind.Area && Only.area != AreaKind.Ladder) continue;
                    yield return new Part(axis, 1);
                    yield return new Part(axis, -1);
                }
                yield break;
            }
            if (Mode == HandleMode.Size) yield return new Part(Part.Even, 1);
            if (Mode == HandleMode.Move || Only is { kind: MapObjectKind.Piece })
                for (var axis = 0; axis < 3; axis++) yield return new Part(axis, 1);
        }

        static Vector3 AxisOf(int axis) => new() { [axis] = 1 };

        /// <summary>Direction in which a handle is pulled.</summary>
        Vector3 DirectionOf(Part part)
        {
            var direction = AxisOf(part.axis) * part.sign;
            return Mode == HandleMode.Size && Only != null ? Only.Rotation * direction : direction;
        }

        Vector3 PlaceOf(Part part, MapObject target)
        {
            if (part.axis == Part.Even) return pivot;
            if (!HasSides) return pivot + DirectionOf(part) * Reach;
            var box = view.BoxOf(target);
            return target.position + target.Rotation * (box.center + Vector3.Scale(AxisOf(part.axis) * part.sign, box.extents));
        }

        // ---------------------------------------------------------------- mouse

        /// <summary>Marks the handle under the mouse.</summary>
        public bool Hover(Vector2 mouse)
        {
            hovered = null;
            var closest = GrabDistance;
            if (targets.Length == 0 || Reach <= 0) return false;
            foreach (var part in Parts())
            {
                var distance = DistanceTo(part, mouse);
                if (distance >= closest) continue;
                closest = distance;
                hovered = part;
            }
            return hovered != null;
        }

        float DistanceTo(Part part, Vector2 mouse)
        {
            if (Mode == HandleMode.Turn)
            {
                var axis = AxisOf(part.axis);
                var side = Vector3.Cross(axis, part.axis == 1 ? Vector3.forward : Vector3.up) * Reach;
                var best = float.MaxValue;
                for (var i = 0; i < RingChecks; i++)
                    best = Mathf.Min(best, DistanceToLine(mouse, pivot + Quaternion.AngleAxis(i * 360f / RingChecks, axis) * side, pivot + Quaternion.AngleAxis((i + 1) * 360f / RingChecks, axis) * side));
                return best;
            }
            var place = PlaceOf(part, Only);
            return Mode == HandleMode.Move ? DistanceToLine(mouse, Vector3.Lerp(pivot, place, .15f), place) : DistanceToLine(mouse, place, place);
        }

        /// <summary>Distance on the screen between the mouse and a line in the scene.</summary>
        float DistanceToLine(Vector2 mouse, Vector3 from, Vector3 to)
        {
            Vector3 a = camera.WorldToScreenPoint(from), b = camera.WorldToScreenPoint(to);
            if (a.z <= 0 || b.z <= 0) return float.MaxValue;
            // The distance does not depend on the resolution of the screen.
            var scale = 720f / camera.pixelHeight;
            Vector2 line = b - a, toMouse = mouse - (Vector2)a;
            var share = line.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(toMouse, line) / line.sqrMagnitude) : 0;
            return (toMouse - line * share).magnitude * scale;
        }

        public bool TryGrab(Vector2 mouse)
        {
            if (!Hover(mouse) || !TryMeasure(hovered.Value, mouse, out start, out startDirection)) return false;
            held = hovered;
            return true;
        }

        /// <summary>Lets go of the handle and forgets the movement.</summary>
        public void Drop() => held = null;

        /// <summary>Where the mouse is along the axis of a handle, or its direction from the centre of a ring.</summary>
        bool TryMeasure(Part part, Vector2 mouse, out float along, out Vector3 direction)
        {
            (along, direction) = (0, Vector3.zero);
            var ray = camera.ScreenPointToRay(mouse);
            if (Mode == HandleMode.Turn)
            {
                if (!new Plane(AxisOf(part.axis), pivot).Raycast(ray, out var distance)) return false;
                direction = ray.GetPoint(distance) - pivot;
                return direction.sqrMagnitude > 0;
            }
            if (part.axis == Part.Even)
            {
                // Pulling up or to the right makes the objects larger.
                var offset = (mouse - (Vector2)camera.WorldToScreenPoint(pivot)) / (camera.pixelHeight * ScreenSize);
                along = 1 + offset.x + offset.y;
                return true;
            }
            var axis = DirectionOf(part);
            // Closest point of the axis to the ray.
            var between = pivot - ray.origin;
            float share = Vector3.Dot(axis, ray.direction), divisor = 1 - share * share;
            if (divisor < .0001f) return false;
            along = (share * Vector3.Dot(ray.direction, between) - Vector3.Dot(axis, between)) / divisor;
            return true;
        }

        /// <summary>State of an object with the handle at the place of the mouse.</summary>
        public MapObject[] Pull(Vector2 mouse)
        {
            if (held is not { } part || !TryMeasure(part, mouse, out var along, out var direction)) return null;
            var results = targets.Select(target => target.Copy()).ToArray();
            switch (Mode)
            {
                case HandleMode.Move:
                    // The first object decides, the others keep their distance to it.
                    var origin = targets.Length == 1 ? targets[0].position[part.axis] : pivot[part.axis];
                    var way = snap.Length(origin + along - start) - origin;
                    foreach (var result in results) result.position += AxisOf(part.axis) * way;
                    break;
                case HandleMode.Turn:
                    Turn(results, pivot, AxisOf(part.axis), snap.Degrees(Vector3.SignedAngle(startDirection, direction, AxisOf(part.axis))));
                    break;
                default:
                    if (part.axis == Part.Even) Resize(results, pivot, Mathf.Max(SmallestScale, snap.Scale(along / start)));
                    else if (HasSides) MoveSide(results[0], part, along - start);
                    else results[0].size[part.axis] = Mathf.Max(SmallestScale, snap.Scale(targets[0].size[part.axis] * Mathf.Max(0, along / start)));
                    break;
            }
            foreach (var result in results) Tidy(result);
            return results;
        }

        public static void Tidy(MapObject target)
        {
            target.position = SnapSettings.Tidy(MapData.Limit(target.position));
            target.rotation = SnapSettings.Tidy(target.rotation);
            var size = SnapSettings.Tidy(target.size);
            target.size = Vector3.Max(Vector3.one * MapData.Smallest, Vector3.Min(size, Vector3.one * MapData.Largest));
        }

        public static void Turn(IEnumerable<MapObject> objects, Vector3 pivot, Vector3 axis, float degrees)
        {
            var turn = Quaternion.AngleAxis(degrees, axis);
            foreach (var target in objects)
            {
                target.position = pivot + turn * (target.position - pivot);
                if (target.HasDirection) target.Rotation = turn * target.Rotation;
            }
        }

        static void Resize(IEnumerable<MapObject> objects, Vector3 pivot, float factor)
        {
            foreach (var target in objects)
            {
                target.position = pivot + (target.position - pivot) * factor;
                if (target.kind == MapObjectKind.Light) target.range = Mathf.Clamp(target.range * factor, .1f, Maps.MapFile.LongestRange);
                else target.size *= factor;
            }
        }

        /// <summary>Moves one side of a block. The opposite side stays where it is.</summary>
        void MoveSide(MapObject target, Part part, float way)
        {
            var before = target.size[part.axis];
            var after = Mathf.Clamp(snap.Length(before + way), Mathf.Max(MapData.Smallest, snap.Step), MapData.Largest);
            target.size[part.axis] = after;
            target.position += target.Rotation * (AxisOf(part.axis) * (part.sign * (after - before) / 2));
        }

        // ---------------------------------------------------------------- drawing

        /// <param name="shown">State of the selected object that is on the screen, which differs while a handle is pulled.</param>
        public void Draw(EditorMarks marks, IReadOnlyList<MapObject> shown)
        {
            if (targets.Length == 0 || Reach <= 0) return;
            var reach = Reach;
            var centre = Mode == HandleMode.Move && held != null && shown.Count > 0 ? pivot + shown[0].position - targets[0].position : pivot;
            foreach (var part in Parts())
            {
                if (held != null && !held.Value.Equals(part)) continue;
                var color = (held ?? hovered) is { } active && active.Equals(part) ? activeColor : part.axis == Part.Even ? evenColor : axisColors[part.axis];
                if (Mode == HandleMode.Move) marks.Arrow(centre, AxisOf(part.axis), reach, color);
                else if (Mode == HandleMode.Turn) marks.Ring(pivot, AxisOf(part.axis), reach, color);
                else
                {
                    var place = PlaceOf(part, shown.Count > 0 ? shown[0] : Only);
                    var size = Vector3.Dot(place - camera.transform.position, camera.transform.forward) / Vector3.Dot(pivot - camera.transform.position, camera.transform.forward) * reach * CubeSize;
                    if (size > 0) marks.Cube(place, Only?.Rotation ?? Quaternion.identity, size, color);
                }
            }
        }
    }
}
