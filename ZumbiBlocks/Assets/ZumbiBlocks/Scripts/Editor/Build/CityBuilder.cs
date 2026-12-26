using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.Editor
{
    /// <summary>
    /// Builds the city scene from its map (Data/Maps/City.json). The scene has the same objects as a map that is built when a
    /// match starts, but its navigation and its drawing batches are prepared in advance.
    /// </summary>
    static class CityBuilder
    {
        const string ScenePath = ProjectAssets.Root + "Scenes/City.unity";
        const string DataFolder = ProjectAssets.Root + "Scenes/City";

        [MenuItem("ZumbiBlocks/Build/City Scene")]
        public static void Build()
        {
            var map = MapFile.ReadCity();
            ProjectAssets.CreateFolder(DataFolder);
            var scene = StageBuilder.NewScene();

            var city = new GameObject("City").transform;
            BuildGround(map.objects.Where(entry => entry.kind == MapObjectKind.Block), Child(city, "Ground"));
            BuildPieces(map.objects.Where(entry => entry.kind == MapObjectKind.Piece), Child(city, "Scenery"));
            SaveAsset(MapNavigation.Build(city.gameObject), DataFolder + "/Navigation.asset");
            BuildAreas(map.objects.Where(entry => entry.kind == MapObjectKind.Area), new GameObject("Spawn Areas").transform);

            StageBuilder.BuildMatch(StageBuilder.BuildSun(), false);
            StageBuilder.BuildCamera().AddComponent<Spectator>();
            InterfaceBuilder.BuildHud();
            StageBuilder.Save(scene, ScenePath);
        }

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        /// <summary>Streets and floors are boxes. They share one mesh, coloured by their place in the palette texture.</summary>
        static void BuildGround(IEnumerable<MapObject> blocks, Transform parent)
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var palette = PaletteColors.Of(MaterialLibrary.PaletteSet(0));
            var parts = new List<CombineInstance>();
            foreach (var block in blocks)
            {
                var holder = Child(parent, "Block");
                MapBuilder.Place(holder, block);
                holder.gameObject.AddComponent<BoxCollider>();
                holder.gameObject.layer = GameLayers.World;
                var part = Object.Instantiate(cube);
                part.uv = Enumerable.Repeat(palette.Find(block.color), cube.vertexCount).ToArray();
                parts.Add(new CombineInstance { mesh = part, transform = holder.localToWorldMatrix });
            }
            var mesh = new Mesh { name = "Ground" };
            mesh.CombineMeshes(parts.ToArray());
            mesh.tangents = null;
            mesh.uv2 = null;
            foreach (var part in parts) Object.DestroyImmediate(part.mesh);
            SaveAsset(mesh, DataFolder + "/Ground.asset");
            parent.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            parent.gameObject.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Load("M_Palette");
            parent.gameObject.AddComponent<Surface>().Kind = SurfaceKind.Default;
            parent.gameObject.layer = GameLayers.World;
            GameObjectUtility.SetStaticEditorFlags(parent.gameObject, StaticEditorFlags.BatchingStatic);
        }

        static void BuildPieces(IEnumerable<MapObject> pieces, Transform parent)
        {
            var catalog = GameContent.Original.Pieces;
            foreach (var entry in pieces)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(catalog.Find(entry.piece).Prefab, parent);
                MapBuilder.Place(model.transform, entry);
                if (entry.paint > 0) MapBuilder.Paint(model, catalog.Paints[0], catalog.Paints[entry.paint]);
                foreach (var part in model.GetComponentsInChildren<Transform>())
                    GameObjectUtility.SetStaticEditorFlags(part.gameObject, StaticEditorFlags.BatchingStatic);
            }
        }

        static void BuildAreas(IEnumerable<MapObject> areas, Transform parent)
        {
            var builder = new MapBuilder(GameContent.Original.Pieces);
            foreach (var group in areas.GroupBy(entry => entry.area))
            {
                var holder = Child(parent, group.Key + " Areas");
                foreach (var entry in group) builder.Create(entry, holder);
            }
        }

        static void SaveAsset(Object asset, string path)
        {
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
        }
    }
}
