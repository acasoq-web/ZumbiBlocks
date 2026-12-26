using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Turns the objects of a map into objects of a scene. Matches and the map editor build them in the same way.</summary>
    public sealed class MapBuilder
    {
        readonly MapPieceCatalog catalog;
        readonly Dictionary<Color32, Material> colors = new();
        readonly Dictionary<(BlockShape, int), Mesh> meshes = new();

        public MapBuilder(MapPieceCatalog catalog) => this.catalog = catalog;

        /// <summary>Builds a whole map. Objects that look alike are drawn together afterwards and cannot be moved.</summary>
        public void Build(MapData map, Transform parent)
        {
            foreach (var entry in map.objects) Create(entry, parent);
            StaticBatchingUtility.Combine(parent.gameObject);
            Physics.SyncTransforms();
        }

        /// <summary>Frees the meshes and materials. Nothing built with them may be in use.</summary>
        public void Release()
        {
            foreach (var material in colors.Values) Object.Destroy(material);
            foreach (var mesh in meshes.Values) Object.Destroy(mesh);
            colors.Clear();
            meshes.Clear();
        }

        public GameObject Create(MapObject source, Transform parent)
        {
            var result = source.kind switch
            {
                MapObjectKind.Piece => CreatePiece(source, parent),
                MapObjectKind.Block => CreateBlock(source, parent),
                MapObjectKind.Light => CreateLight(source, parent),
                _ => CreateArea(source, parent)
            };
            Place(result.transform, source);
            return result;
        }

        public static void Place(Transform target, MapObject source)
        {
            target.SetLocalPositionAndRotation(source.position, source.Rotation);
            target.localScale = source.kind == MapObjectKind.Light ? Vector3.one : source.size;
        }

        /// <summary>Tells whether moving the object is enough to show another version of it.</summary>
        public static bool OnlyMoved(MapObject before, MapObject after)
        {
            var moved = before.Copy();
            (moved.position, moved.rotation, moved.size) = (after.position, after.rotation, after.size);
            return moved.IsSame(after) && (after.kind != MapObjectKind.Block || StepsOf(before) == StepsOf(after));
        }

        // ---------------------------------------------------------------- pieces

        GameObject CreatePiece(MapObject source, Transform parent)
        {
            var piece = catalog.Find(source.piece);
            var model = Object.Instantiate(piece.Prefab, parent);
            model.name = piece.Key;
            if (piece.IsBare) Complete(model, piece);
            if (source.paint > 0 && source.paint < catalog.Paints.Count) Paint(model, catalog.Paints[0], catalog.Paints[source.paint]);
            return model;
        }

        /// <summary>Gives a model of a mod the colliders and the settings that the pieces of the game already have.</summary>
        static void Complete(GameObject model, MapPiece piece)
        {
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>())
            {
                Simplify(part);
                if (piece.IsSolid) part.gameObject.AddComponent<MeshCollider>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            }
            model.AddComponent<Surface>().Kind = piece.Surface;
            model.SetLayerRecursively(piece.IsSolid ? GameLayers.World : 0);
        }

        /// <summary>The game is lit without shadows and probes.</summary>
        public static void Simplify(Renderer part)
        {
            part.shadowCastingMode = ShadowCastingMode.Off;
            part.receiveShadows = false;
            part.lightProbeUsage = LightProbeUsage.Off;
            part.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>Exchanges the colour set of a model. Parts with other materials stay as they are.</summary>
        public static void Paint(GameObject model, Material original, Material set)
        {
            foreach (var part in model.GetComponentsInChildren<Renderer>())
            {
                var materials = part.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != original) continue;
                    materials[i] = set;
                    changed = true;
                }
                if (changed) part.sharedMaterials = materials;
            }
        }

        // ---------------------------------------------------------------- blocks

        static int StepsOf(MapObject block) => block.shape == BlockShape.Stairs ? BlockMesh.StepsFor(block.size.y) : 0;

        GameObject CreateBlock(MapObject source, Transform parent)
        {
            var key = (source.shape, StepsOf(source));
            if (!meshes.TryGetValue(key, out var mesh)) meshes[key] = mesh = BlockMesh.Create(source.shape, key.Item2);
            var block = Child(source.shape.ToString(), parent);
            block.layer = GameLayers.World;
            block.AddComponent<MeshFilter>().sharedMesh = mesh;
            var part = block.AddComponent<MeshRenderer>();
            part.sharedMaterial = MaterialOf(source.color);
            Simplify(part);
            if (source.shape == BlockShape.Box) block.AddComponent<BoxCollider>();
            else block.AddComponent<MeshCollider>().sharedMesh = mesh;
            block.AddComponent<Surface>().Kind = source.surface;
            return block;
        }

        Material MaterialOf(Color color)
        {
            if (colors.TryGetValue(color, out var material)) return material;
            material = new Material(catalog.Block) { name = "Block", hideFlags = HideFlags.DontSave, color = color };
            return colors[color] = material;
        }

        // ---------------------------------------------------------------- lamps and areas

        static GameObject CreateLight(MapObject source, Transform parent)
        {
            var lamp = Child("Light", parent);
            var light = lamp.AddComponent<Light>();
            light.type = source.light == LampShape.Cone ? LightType.Spot : LightType.Point;
            light.shadows = LightShadows.None;
            light.color = source.color;
            light.range = source.range;
            light.intensity = source.strength;
            light.spotAngle = source.cone;
            light.innerSpotAngle = source.cone * (1 - source.softness);
            if (source.nightOnly || source.effect != LampEffect.Steady) lamp.AddComponent<MapLamp>().Prepare(source);
            return lamp;
        }

        static GameObject CreateArea(MapObject source, Transform parent)
        {
            var area = Child(source.area.ToString(), parent);
            if (source.area == AreaKind.Ladder)
            {
                area.layer = GameLayers.Interactable;
                area.AddComponent<BoxCollider>().isTrigger = true;
                area.AddComponent<Ladder>();
                return area;
            }
            // The area joins the list of its kind when it becomes active, so the kind has to be known before.
            area.SetActive(false);
            area.AddComponent<SpawnArea>().Kind = source.area switch
            {
                AreaKind.Players => SpawnKind.Player,
                AreaKind.Zombies => SpawnKind.Zombie,
                AreaKind.Items => SpawnKind.Item,
                _ => SpawnKind.Supply
            };
            area.SetActive(true);
            return area;
        }

        static GameObject Child(string name, Transform parent)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }
    }
}
