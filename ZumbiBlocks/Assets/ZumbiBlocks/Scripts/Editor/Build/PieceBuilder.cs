using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.Editor
{
    /// <summary>Turns the models of the scenery into the pieces that maps are made of, with colliders, surfaces and ladders.</summary>
    static class PieceBuilder
    {
        const string PrefabFolder = "Map/", CollisionFolder = ProjectAssets.Root + "Prefabs/Map/Collision";

        // Colours of the palette, by their number.
        const int AnyColor = -1, Blue = 26, LightGrey = 43, Steel = 45, DarkSteel = 46, Soil = 48, Green = 54, Iron = 82, DoorWood = 113;

        /// <summary>Every piece, with the depth of its foundation.</summary>
        static readonly (string model, PieceGroup group, float sink)[] pieces =
        {
            ("SmallHouse_Flat", PieceGroup.Buildings, .15f), ("SmallHouse_Shed", PieceGroup.Buildings, .15f), ("House_Garage", PieceGroup.Buildings, .15f),
            ("House_RoofHatch", PieceGroup.Buildings, .94f), ("House_TwoStorey", PieceGroup.Buildings, 1.01f), ("ApartmentBlock", PieceGroup.Buildings, .15f),
            ("ClosedBlock_A", PieceGroup.Buildings, .2f), ("ClosedBlock_B", PieceGroup.Buildings, .2f), ("ClosedBlock_C", PieceGroup.Buildings, .2f),
            ("Office", PieceGroup.Buildings, .12f), ("Supermarket", PieceGroup.Buildings, .28f), ("SupermarketWall", PieceGroup.Fences, .28f),
            ("PoliceStation", PieceGroup.Buildings, .15f),
            ("MilitaryBarrack", PieceGroup.Buildings, .07f), ("Watchtower", PieceGroup.Buildings, .22f),
            ("Fence_Low", PieceGroup.Fences, .09f), ("Fence_Low_Short", PieceGroup.Fences, .09f),
            ("PerimeterWall", PieceGroup.Fences, .17f),
            ("Sidewalk", PieceGroup.Street, 1.46f), ("StreetLamp", PieceGroup.Street, .23f), ("Sign_Stop", PieceGroup.Street, .6f),
            ("Sign_TurnRight", PieceGroup.Street, .3f), ("WaitingBench", PieceGroup.Street, .04f),
            ("Tree_Large", PieceGroup.Nature, .28f), ("Tree_Small", PieceGroup.Nature, .08f), ("TreePlanter", PieceGroup.Nature, .36f), ("Water", PieceGroup.Nature, 0),
            ("Ladder_OneStorey", PieceGroup.Objects, 0), ("Ladder_TwoStorey", PieceGroup.Objects, 0), ("ShippingContainer", PieceGroup.Objects, .03f),
            ("StoreCounter", PieceGroup.Objects, 0), ("StoreShelf", PieceGroup.Objects, 0), ("WaterTank", PieceGroup.Objects, 0), ("WoodChair", PieceGroup.Objects, 0),
            ("WoodCrate", PieceGroup.Objects, 0), ("WoodPlankPile", PieceGroup.Objects, 0)
        };

        /// <summary>Parts of the city that are easier to make with blocks on another map. The editor does not offer them.</summary>
        static readonly string[] hidden = { "Sidewalk", "PerimeterWall", "SupermarketWall" };

        /// <summary>Volumes that players climb in, which face the climbing direction.</summary>
        static readonly (string model, Vector3 position, float turn, Vector3 size)[] ladders =
        {
            ("Ladder_OneStorey", new(0, 2.2f, -.061f), 0, new(1, 4.55f, .188f)),
            ("Ladder_TwoStorey", new(0, 4.38f, -.061f), 0, new(1, 9.1f, .188f)),
            ("Watchtower", new(-.036f, 4.008f, 1.807f), 180, new(.946f, 7.635f, .116f))
        };

        /// <summary>What the parts of the models are made of. Everything else is stone, plaster or earth.</summary>
        static readonly (string model, SurfaceKind kind, int[] colors)[] materials =
        {
            ("ShippingContainer", SurfaceKind.Metal, new[] { AnyColor }),
            ("StoreShelf", SurfaceKind.Metal, new[] { AnyColor }),
            ("Sign_", SurfaceKind.Metal, new[] { AnyColor }),
            ("House_TwoStorey", SurfaceKind.Metal, new[] { Iron }),
            ("PoliceStation", SurfaceKind.Metal, new[] { Iron }),
            ("Tree_", SurfaceKind.Wood, new[] { AnyColor }),
            ("TreePlanter", SurfaceKind.Wood, new[] { Soil }),
            ("ClosedBlock_A", SurfaceKind.Wood, new[] { LightGrey, DoorWood }),
            ("ClosedBlock_B", SurfaceKind.Wood, new[] { Blue }),
            ("ClosedBlock_C", SurfaceKind.Wood, new[] { Green, DoorWood }),
            ("", SurfaceKind.Metal, new[] { Steel, DarkSteel })
        };

        [MenuItem("ZumbiBlocks/Build/Map Pieces")]
        public static void BuildOnly()
        {
            var content = ProjectAssets.Asset<GameContent>("Resources/GameContent");
            Build(content);
            content.Materials = MaterialLibrary.All();
            EditorUtility.SetDirty(content);
            AssetDatabase.SaveAssetIfDirty(content);
        }

        /// <summary>Builds the prefabs and gives the content its catalogue and the map of the city.</summary>
        public static void Build(GameContent content)
        {
            MaterialLibrary.BuildForMaps();
            ProjectAssets.CreateFolder(CollisionFolder);
            var catalog = ProjectAssets.Data<MapPieceCatalog>("Maps/MapPieces");
            var paints = Enumerable.Range(0, MaterialLibrary.PaletteSetCount).Select(MaterialLibrary.PaletteSet).ToArray();
            var sets = paints.Select(PaletteColors.Of).ToArray();
            catalog.Set(pieces.Select(entry =>
            {
                var prefab = BuildPrefab(entry.model);
                return new MapPiece
                {
                    Key = entry.model,
                    Group = entry.group,
                    Sink = entry.sink,
                    IsHidden = hidden.Contains(entry.model),
                    Prefab = prefab,
                    CanPaint = CanPaint(prefab, sets)
                };
            }), paints, MaterialLibrary.Load("M_Block"));
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            content.Pieces = catalog;
            content.CityMap = ProjectAssets.Load<TextAsset>("Data/Maps/City.json");
        }

        /// <summary>Tells whether some colour of the model is different in another set.</summary>
        static bool CanPaint(GameObject prefab, PaletteColors[] sets)
        {
            foreach (var part in prefab.GetComponentsInChildren<MeshFilter>())
            {
                var surfaces = part.GetComponent<Renderer>().sharedMaterials;
                for (var i = 0; i < surfaces.Length; i++)
                {
                    if (surfaces[i] != MaterialLibrary.PaletteSet(0)) continue;
                    var uv = part.sharedMesh.uv;
                    if (part.sharedMesh.GetTriangles(i).Any(corner => sets.Any(set => set.At(uv[corner]) != sets[0].At(uv[corner])))) return true;
                }
            }
            return false;
        }

        static GameObject BuildPrefab(string name)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(ProjectAssets.Model("SM_" + name));
            model.name = name;
            // Nobody walks on water.
            var open = name == "Water";
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>())
            {
                MapBuilder.Simplify(part);
                if (open) continue;
                var solid = SolidMesh(part);
                part.gameObject.AddComponent<MeshCollider>().sharedMesh = solid;
                SetSurface(part.gameObject.AddComponent<Surface>(), name, solid);
            }
            model.SetLayerRecursively(open ? 0 : GameLayers.World);
            if (open) model.AddComponent<WaterSurface>();
            foreach (var volume in ladders.Where(volume => volume.model == name)) AddLadder(model.transform, volume.position, volume.turn, volume.size);
            return ProjectAssets.SavePrefab(model, PrefabFolder + name);
        }

        static void AddLadder(Transform model, Vector3 position, float turn, Vector3 size)
        {
            var holder = new GameObject("Ladder") { layer = GameLayers.Interactable };
            holder.transform.SetParent(model, false);
            holder.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, turn, 0));
            var box = holder.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            holder.AddComponent<Ladder>();
        }

        static void SetSurface(Surface surface, string model, Mesh mesh)
        {
            var rules = materials.Where(rule => model.StartsWith(rule.model)).ToArray();
            var corners = mesh.triangles;
            var uv = mesh.uv;
            var kinds = new SurfaceKind[corners.Length / 3];
            for (var i = 0; i < kinds.Length; i++)
            {
                var centre = (uv[corners[i * 3]] + uv[corners[i * 3 + 1]] + uv[corners[i * 3 + 2]]) / 3;
                var color = (int)(centre.y * MaterialLibrary.PaletteSide) * MaterialLibrary.PaletteSide + (int)(centre.x * MaterialLibrary.PaletteSide);
                kinds[i] = rules.FirstOrDefault(rule => rule.colors[0] == AnyColor || rule.colors.Contains(color)).kind;
            }
            surface.Kind = kinds[0];
            if (kinds.Distinct().Count() > 1) surface.triangles = kinds;
        }

        /// <summary>Leaves do not collide. A model without them uses its own mesh.</summary>
        static Mesh SolidMesh(MeshRenderer part)
        {
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var surfaces = part.sharedMaterials;
            if (surfaces.All(material => material.name != "M_Leaves")) return mesh;
            var path = CollisionFolder + "/" + mesh.name + "_Collision.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved != null && saved.uv.Length > 0) return saved;
            AssetDatabase.DeleteAsset(path);
            var triangles = new List<int>();
            for (var i = 0; i < surfaces.Length; i++)
                if (surfaces[i].name != "M_Leaves") triangles.AddRange(mesh.GetTriangles(i));
            var solid = new Mesh { name = mesh.name + "_Collision", vertices = mesh.vertices, uv = mesh.uv };
            solid.SetTriangles(triangles, 0);
            solid.Optimize();
            AssetDatabase.CreateAsset(solid, path);
            return solid;
        }
    }
}
