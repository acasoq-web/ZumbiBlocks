using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.UI
{
    /// <summary>Tells which object of the map a part of the scene belongs to.</summary>
    sealed class MapObjectTag : MonoBehaviour
    {
        public int Id { get; set; }
    }

    /// <summary>
    /// Shows the objects of a document in the scene and finds them under the mouse. Lamps and areas, which cannot be seen in a
    /// match, get a mark.
    /// </summary>
    sealed class MapView : IDisposable
    {
        /// <summary>Layer of the marks, which are not part of the map.</summary>
        public const int MarkLayer = GameLayers.Interactable;
        const int PickMask = GameLayers.WorldMask | 1 << MarkLayer;
        const float Farthest = 2000, LampSize = .5f, SlabHeight = .15f, AreaHeight = 1, AreaOpacity = .45f;

        static readonly int colorProperty = Shader.PropertyToID("_BaseColor");

        readonly MapBuilder builder;
        readonly MapPieceCatalog catalog;
        readonly Material markMaterial;
        readonly Dictionary<int, (MapObject state, GameObject target)> shown = new();
        readonly Dictionary<string, Bounds> pieceBoxes = new();
        readonly RaycastHit[] hits = new RaycastHit[64];
        readonly Mesh cube, ball;
        bool marksVisible = true;

        /// <summary>Parent of every object of the map.</summary>
        public Transform World { get; } = new GameObject("World").transform;

        public MapView(MapPieceCatalog catalog, Material markMaterial)
        {
            (this.catalog, this.markMaterial) = (catalog, markMaterial);
            builder = new MapBuilder(catalog);
            cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            ball = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        }

        public void Dispose()
        {
            if (World != null) Object.Destroy(World.gameObject);
            builder.Release();
        }

        // ---------------------------------------------------------------- objects

        /// <summary>Shows the current state of an object. Null removes it.</summary>
        public void Show(int id, MapObject state)
        {
            if (shown.TryGetValue(id, out var known))
            {
                if (state != null && MapBuilder.OnlyMoved(known.state, state))
                {
                    MapBuilder.Place(known.target.transform, state);
                    if (state.kind == MapObjectKind.Area) FitMark(known.target.transform, state);
                    shown[id] = (state, known.target);
                    return;
                }
                known.target.SetActive(false);
                Object.Destroy(known.target);
                shown.Remove(id);
            }
            if (state == null) return;
            var target = builder.Create(state, World);
            target.AddComponent<MapObjectTag>().Id = id;
            AddMark(target, state);
            shown[id] = (state, target);
        }

        /// <summary>Creates an object that only shows what is about to be placed.</summary>
        public GameObject CreateGhost(MapObject state)
        {
            var ghost = builder.Create(state, null);
            AddMark(ghost, state);
            foreach (var collider in ghost.GetComponentsInChildren<Collider>()) collider.enabled = false;
            return ghost;
        }

        public GameObject Find(int id) => shown.TryGetValue(id, out var known) ? known.target : null;

        public void ShowMarks(bool visible)
        {
            marksVisible = visible;
            foreach (var (_, target) in shown.Values)
                if (target.transform.Find("Mark") is { } mark) mark.gameObject.SetActive(visible);
        }

        void AddMark(GameObject target, MapObject state)
        {
            if (state.kind == MapObjectKind.Light)
            {
                var lamp = Mark(target.transform, ball, state.color);
                lamp.localScale = Vector3.one * LampSize;
                lamp.gameObject.AddComponent<SphereCollider>();
                if (state.light != LampShape.Cone) return;
                // A short beam shows where the lamp points.
                var beam = Mark(lamp, cube, state.color);
                beam.localPosition = Vector3.forward * .9f;
                beam.localScale = new Vector3(.4f, .4f, 1);
            }
            else if (state.kind == MapObjectKind.Area)
            {
                var slab = Mark(target.transform, cube, ColorOf(state.area));
                slab.gameObject.AddComponent<BoxCollider>();
                FitMark(target.transform, state);
            }
            else if (target.GetComponentsInChildren<Collider>().All(collider => collider.isTrigger))
            {
                // Models without collision can still be clicked.
                foreach (var part in target.GetComponentsInChildren<MeshFilter>())
                {
                    var shape = new GameObject("Click area") { layer = MarkLayer };
                    shape.transform.SetParent(part.transform, false);
                    shape.AddComponent<MeshCollider>().sharedMesh = part.sharedMesh;
                }
            }
        }

        Transform Mark(Transform parent, Mesh mesh, Color color)
        {
            var mark = new GameObject("Mark") { layer = MarkLayer };
            mark.transform.SetParent(parent, false);
            mark.AddComponent<MeshFilter>().sharedMesh = mesh;
            var part = mark.AddComponent<MeshRenderer>();
            part.sharedMaterial = markMaterial;
            MapBuilder.Simplify(part);
            var block = new MaterialPropertyBlock();
            color.a = AreaOpacity;
            block.SetColor(colorProperty, color);
            part.SetPropertyBlock(block);
            mark.SetActive(marksVisible);
            return mark.transform;
        }

        /// <summary>Areas on the ground are shown as a thin slab, whatever height they have.</summary>
        static void FitMark(Transform area, MapObject state)
        {
            if (state.area == AreaKind.Ladder) return;
            var mark = area.Find("Mark");
            mark.localScale = new Vector3(1, SlabHeight / state.size.y, 1);
            mark.localPosition = new Vector3(0, SlabHeight / 2 / state.size.y, 0);
        }

        public static Color ColorOf(AreaKind area) => area switch
        {
            AreaKind.Players => new Color(.1f, .6f, 1),
            AreaKind.Zombies => new Color(1, .15f, .1f),
            AreaKind.Items => new Color(1, .85f, .1f),
            AreaKind.Supplies => new Color(.2f, 1, .3f),
            _ => new Color(1, .5f, 0)
        };

        // ---------------------------------------------------------------- measures

        /// <summary>Limits of an object in metres, without its place and direction.</summary>
        public Bounds BoxOf(MapObject state)
        {
            switch (state.kind)
            {
                case MapObjectKind.Piece:
                    if (!pieceBoxes.TryGetValue(state.piece, out var box)) pieceBoxes[state.piece] = box = Measure(catalog.Find(state.piece).Prefab);
                    return new Bounds(Vector3.Scale(box.center, state.size), Vector3.Scale(box.size, state.size));
                case MapObjectKind.Light:
                    return new Bounds(Vector3.zero, Vector3.one * LampSize);
                case MapObjectKind.Area when state.area != AreaKind.Ladder:
                    return new Bounds(Vector3.up * AreaHeight / 2, new Vector3(state.size.x, AreaHeight, state.size.z));
                default:
                    return new Bounds(Vector3.zero, state.size);
            }
        }

        static Bounds Measure(GameObject prefab)
        {
            var result = new Bounds();
            var first = true;
            var toModel = prefab.transform.worldToLocalMatrix;
            foreach (var part in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var box = BoundsOf(part.sharedMesh.bounds, toModel * part.transform.localToWorldMatrix);
                if (first) result = box;
                else result.Encapsulate(box);
                first = false;
            }
            return result;
        }

        /// <summary>Limits along the axes of the world.</summary>
        public Bounds LimitsOf(MapObject state) => BoundsOf(BoxOf(state), Matrix4x4.TRS(state.position, state.Rotation, Vector3.one));

        public Bounds LimitsOf(IEnumerable<MapObject> states)
        {
            var result = new Bounds();
            var first = true;
            foreach (var state in states)
            {
                if (first) result = LimitsOf(state);
                else result.Encapsulate(LimitsOf(state));
                first = false;
            }
            return result;
        }

        static Bounds BoundsOf(Bounds box, Matrix4x4 matrix)
        {
            Vector3 x = matrix.GetColumn(0) * box.extents.x, y = matrix.GetColumn(1) * box.extents.y, z = matrix.GetColumn(2) * box.extents.z;
            var size = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return new Bounds(matrix.MultiplyPoint3x4(box.center), size * 2);
        }

        // ---------------------------------------------------------------- finding

        /// <summary>Every object under a ray, the closest one first.</summary>
        public List<(int id, Vector3 point)> FindAll(Ray ray)
        {
            var count = Physics.RaycastNonAlloc(ray, hits, Farthest, PickMask, QueryTriggerInteraction.Collide);
            var found = new List<(int, Vector3)>();
            foreach (var hit in hits.Take(count).OrderBy(hit => hit.distance))
                if (hit.collider.GetComponentInParent<MapObjectTag>() is { } tag && !found.Exists(known => known.Item1 == tag.Id)) found.Add((tag.Id, hit.point));
            return found;
        }

        /// <summary>Finds the solid surface under a ray. Without one, it is the plane at height zero.</summary>
        public static bool TryFindSurface(Ray ray, out Vector3 point, out Vector3 normal)
        {
            normal = Vector3.up;
            if (Physics.Raycast(ray, out var hit, Farthest, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                (point, normal) = (hit.point, hit.normal);
                return true;
            }
            var reached = new Plane(Vector3.up, 0).Raycast(ray, out var distance) && distance < Farthest;
            point = ray.GetPoint(distance);
            return reached;
        }

        /// <summary>Height of the solid surface below a point, or zero.</summary>
        public static float GroundBelow(Vector3 point) =>
            Physics.Raycast(point, Vector3.down, out var hit, Farthest, GameLayers.WorldMask, QueryTriggerInteraction.Ignore) ? hit.point.y : 0;
    }
}
