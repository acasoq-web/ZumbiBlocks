using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;
using ZumbiBlocks.UI;

namespace ZumbiBlocks.Tests
{
    public class MapTests
    {
        string root;

        static GameContent Content => GameContent.Original;

        [SetUp]
        public void CreateFolder()
        {
            Texts.Load(Content.Texts.text, "en");
            root = Path.Combine(Application.temporaryCachePath, "MapTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        [TearDown]
        public void DeleteFolder() => Directory.Delete(root, true);

        static MapData Read(string objects) => MapFile.Read(JObject.Parse("{ \"objects\": [" + objects + "] }"), "test.json", Content.Pieces, "my-mod");

        static MapObject[] OneOfEach() => new[]
        {
            new MapObject { kind = MapObjectKind.Piece, piece = "House_Garage", position = new Vector3(1.5f, -.15f, -200), rotation = new Vector3(0, 90, 0), size = new Vector3(1, 2, 1), paint = 2 },
            new MapObject { kind = MapObjectKind.Block, shape = BlockShape.Stairs, position = new Vector3(0, 1.25f, 0), rotation = new Vector3(15, 30, 5), size = Vector3.one * 3, color = new Color32(10, 20, 30, 255), surface = SurfaceKind.Wood },
            new MapObject { kind = MapObjectKind.Light, position = Vector3.up, color = new Color32(255, 200, 100, 255), range = 12.5f, strength = 2, nightOnly = true },
            new MapObject { kind = MapObjectKind.Light, position = Vector3.one, rotation = new Vector3(60, 90, 0), light = LampShape.Cone, cone = 35, softness = .25f, effect = LampEffect.Pulse },
            new MapObject { kind = MapObjectKind.Area, area = AreaKind.Supplies, size = new Vector3(4, 1, 6) }
        };

        // ---------------------------------------------------------------- files

        [Test]
        public void MapIsTheSameAfterSaving()
        {
            var map = new MapData { name = "Vila \"Norte\"", description = "A test", hour = 18.5f, hourStays = true, objects = OneOfEach().ToList() };
            var copy = MapFile.Read(JObject.Parse(MapFile.Write(map)), "test.json", Content.Pieces, "");
            Assert.AreEqual((map.name, map.description, map.hour, map.hourStays), (copy.name, copy.description, copy.hour, copy.hourStays));
            Assert.AreEqual(map.objects.Count, copy.objects.Count);
            for (var i = 0; i < map.objects.Count; i++) Assert.IsTrue(map.objects[i].IsSame(copy.objects[i]), MapFile.Write(copy));
        }

        [Test]
        public void CityIsAMapLikeAnyOther()
        {
            var city = MapFile.ReadCity();
            Assert.IsTrue(city.IsPlayable);
            foreach (var area in new[] { AreaKind.Items, AreaKind.Supplies }) Assert.IsTrue(city.HasArea(area), area.ToString());
            Assert.AreEqual(Content.CityMap.text.Replace("\r\n", "\n"), MapFile.Write(city));
        }

        [TestCase("{ \"tree\": 1 }", "maps.error.kind")]
        [TestCase("{ \"piece\": \"Castle\", \"at\": [0, 0, 0] }", "maps.error.piece")]
        [TestCase("{ \"piece\": \"House_Garaje\", \"at\": [0, 0, 0] }", "file.error.similar")]
        [TestCase("{ \"block\": \"Box\" }", "maps.error.place")]
        [TestCase("{ \"block\": \"Box\", \"at\": [9000, 0, 0] }", "maps.error.far")]
        [TestCase("{ \"block\": \"Ball\", \"at\": [0, 0, 0] }", "file.error.choice")]
        [TestCase("{ \"block\": \"Box\", \"at\": [0, 0, 0], \"size\": [1, 0, 1] }", "file.error.range")]
        [TestCase("{ \"block\": \"Box\", \"at\": [0, 0, 0], \"paint\": 1 }", "file.error.name")]
        [TestCase("{ \"piece\": \"WoodCrate\", \"at\": [0, 0, 0], \"paint\": 9 }", "file.error.range")]
        [TestCase("{ \"light\": \"#fff\", \"at\": [0, 0, 0], \"nightOnly\": 1 }", "file.error.bool")]
        [TestCase("{ \"light\": \"#fff\", \"at\": [0, 0, 0], \"cone\": 400 }", "file.error.range")]
        [TestCase("5", "file.error.value")]
        public void MistakesAreExplained(string text, string problem) => Assert.AreEqual(problem, Assert.Throws<ContentException>(() => Read(text)).TextKey);

        [Test]
        public void SavedMapIsFoundAgain()
        {
            var folder = MapLibrary.Folder;
            try
            {
                MapLibrary.Folder = root;
                MapLibrary.Reload();
                var map = MapDocument.NewMap("Praça");
                map.objects.AddRange(OneOfEach());
                var file = MapLibrary.Create(map);
                Assert.AreEqual(Path.Combine(root, "praca.json"), file);
                Assert.AreEqual(Path.Combine(root, "praca-2.json"), MapLibrary.Create(map));
                // Saving again replaces the file and leaves nothing else behind.
                map.description = "New";
                MapLibrary.Save(file, map);
                Assert.AreEqual(2, Directory.GetFiles(root).Length);
                File.WriteAllText(Path.Combine(root, "broken.json"), "{ \"objects\": 5 }");
                MapLibrary.Reload();
                Assert.AreEqual(3, MapLibrary.All.Count);
                Assert.AreEqual(("Praça", "New", ""), (MapLibrary.Find("praca").Name, MapLibrary.Find("praca").Data.description, MapLibrary.Find("praca").Origin));
                Assert.IsNotNull(MapLibrary.Find("broken").Problem);
                Assert.IsFalse(MapLibrary.Find("broken").IsPlayable);
            }
            finally
            {
                MapLibrary.Folder = folder;
                MapLibrary.Reload();
            }
        }

        [Test]
        public void MapKnowsTheModsOfItsPieces()
        {
            var map = MapDocument.NewMap("Port");
            foreach (var piece in new[] { "container-port.Barrel", "WoodCrate", "container-port.Crane", "zoo.Lion" }) map.objects.Add(new MapObject { piece = piece });
            CollectionAssert.AreEqual(new[] { "container-port", "zoo" }, MapInfo.ModsOf(map));
        }

        // ---------------------------------------------------------------- parcels

        [Test]
        public void MapTravelsToOtherPlayers()
        {
            var map = MapFile.ReadCity();
            map.objects.AddRange(OneOfEach());
            Assert.AreEqual(MapFile.Write(map), MapFile.Write(MapParcel.Unpack(MapParcel.Pack(map), Content.Pieces)));
        }

        [Test]
        public void LargestMapFitsInAParcel()
        {
            var random = new System.Random(1);
            float Any() => (float)(random.NextDouble() * 400 - 200);
            var map = new MapData { name = "Large" };
            for (var i = 0; i < MapData.MostObjects; i++)
                map.objects.Add(new MapObject { kind = MapObjectKind.Block, position = new Vector3(Any(), 5, Any()), rotation = new Vector3(Any(), Any(), Any()), size = new Vector3(3.217f, 1.553f, 9.871f), color = new Color32((byte)i, (byte)(i / 7), 9, 255) });
            var parcel = MapParcel.Pack(map);
            Assert.Less(parcel.Length, MapParcel.LargestParcel / 2);
            Assert.AreEqual(MapData.MostObjects, MapParcel.Unpack(parcel, Content.Pieces).objects.Count);
        }

        [Test]
        public void DamagedParcelIsRefused()
        {
            var good = MapParcel.Pack(MapDocument.NewMap("Test"));
            Assert.IsNull(MapParcel.Unpack(null, Content.Pieces));
            Assert.IsNull(MapParcel.Unpack(Array.Empty<byte>(), Content.Pieces));
            Assert.IsNull(MapParcel.Unpack(new byte[MapParcel.LargestParcel + 1], Content.Pieces));
            Assert.IsNull(MapParcel.Unpack(good.Take(good.Length / 2).ToArray(), Content.Pieces));
            var random = new System.Random(3);
            for (var i = 0; i < 200; i++)
            {
                var bytes = (byte[])good.Clone();
                bytes[random.Next(bytes.Length)] = (byte)random.Next(256);
                Assert.DoesNotThrow(() => MapParcel.Unpack(bytes, Content.Pieces));
            }
        }

        [Test]
        public void ParcelCannotFillTheMemory()
        {
            using var result = new MemoryStream();
            using (var zip = new System.IO.Compression.DeflateStream(result, System.IO.Compression.CompressionLevel.Optimal, true))
                for (var i = 0; i < 100; i++) zip.Write(new byte[1024 * 1024], 0, 1024 * 1024);
            Assert.Less(result.Length, MapParcel.LargestParcel);
            Assert.IsNull(MapParcel.Unpack(result.ToArray(), Content.Pieces));
        }

        // ---------------------------------------------------------------- pieces

        [Test]
        public void EveryPieceIsReady()
        {
            foreach (var piece in Content.Pieces.Pieces)
            {
                Assert.IsNotNull(piece.Prefab, piece.Key);
                if (piece.Key != "Water") Assert.IsNotEmpty(piece.Prefab.GetComponentsInChildren<Collider>(), piece.Key);
                foreach (var part in piece.Prefab.GetComponentsInChildren<MeshFilter>()) Assert.IsTrue(part.sharedMesh.isReadable, piece.Key);
                foreach (var language in Texts.Languages)
                {
                    Texts.Load(Content.Texts.text, language);
                    Assert.AreNotEqual("piece." + piece.Key, Texts.Get("piece." + piece.Key));
                }
            }
        }

        /// <summary>A model that can be painted looks different with every colour set.</summary>
        [Test]
        public void EveryColourSetIsUsed()
        {
            var textures = Content.Pieces.Paints.Select(paint =>
            {
                var texture = new Texture2D(2, 2);
                texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(paint.GetTexture("_BaseMap"))));
                return texture;
            }).ToArray();
            foreach (var piece in Content.Pieces.Pieces.Where(piece => piece.CanPaint))
            {
                var places = piece.Prefab.GetComponentsInChildren<MeshFilter>().SelectMany(part => part.sharedMesh.uv).Distinct().ToArray();
                var looks = textures.Select(texture => string.Join("", places.Select(place => ColorUtility.ToHtmlStringRGB(texture.GetPixelBilinear(place.x, place.y))))).ToArray();
                Assert.AreEqual(looks.Length, looks.Distinct().Count(), piece.Key);
            }
            foreach (var texture in textures) UnityEngine.Object.DestroyImmediate(texture);
        }

        [Test]
        public void EveryModelOfTheSceneryIsAPiece()
        {
            var models = AssetDatabase.FindAssets("t:Model", new[] { "Assets/ZumbiBlocks/Art/Buildings", "Assets/ZumbiBlocks/Art/Props" })
                .Select(id => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(id))["SM_".Length..]);
            CollectionAssert.AreEquivalent(models, Content.Pieces.Pieces.Select(piece => piece.Key));
        }

        [Test]
        public void BlocksAreClosed([Values] BlockShape shape)
        {
            var mesh = BlockMesh.Create(shape, 8);
            Assert.That(mesh.bounds.size, Is.EqualTo(Vector3.one).Using<Vector3>((a, b) => (a - b).magnitude < .001f ? 0 : 1));
            // The volume enclosed by the faces is only right when all of them point outwards.
            var (points, corners) = (mesh.vertices, mesh.triangles);
            var volume = 0f;
            for (var i = 0; i < corners.Length; i += 3) volume += Vector3.Dot(points[corners[i]], Vector3.Cross(points[corners[i + 1]], points[corners[i + 2]])) / 6;
            var expected = shape switch { BlockShape.Ramp => .5f, BlockShape.Stairs => 9f / 16, BlockShape.Cylinder => .765f, _ => 1 };
            Assert.AreEqual(expected, volume, .01f);
            var normals = mesh.normals;
            for (var i = 0; i < corners.Length; i += 3)
                Assert.Greater(Vector3.Dot(Vector3.Cross(points[corners[i + 1]] - points[corners[i]], points[corners[i + 2]] - points[corners[i]]), normals[corners[i]]), 0);
            UnityEngine.Object.DestroyImmediate(mesh);
        }

        // ---------------------------------------------------------------- document

        [Test]
        public void ChangesCanBeTakenBack()
        {
            var document = new MapDocument(MapDocument.NewMap("Test"), null);
            var before = MapFile.Write(document.ToMap());
            Assert.IsFalse(document.IsChanged);
            var id = document.Add(new[] { new MapObject { piece = "WoodCrate" } }).Single();
            document.Edit(new[] { id }, state => state.position.x = 5);
            document.Edit(new[] { id }, state => state.position.x = 5);
            document.Remove(new[] { id });
            Assert.IsFalse(document.Objects.ContainsKey(id));
            CollectionAssert.AreEqual(new[] { id }, document.Undo());
            Assert.AreEqual(5, document.Objects[id].position.x);
            document.Undo();
            Assert.AreEqual(0, document.Objects[id].position.x);
            Assert.IsTrue(document.IsChanged);
            document.Undo();
            Assert.IsFalse(document.CanUndo);
            Assert.IsFalse(document.IsChanged);
            Assert.AreEqual(before, MapFile.Write(document.ToMap()));
            document.Redo();
            document.Redo();
            Assert.AreEqual(5, document.Objects[id].position.x);
            // A new change ends the way forward.
            document.Edit(new[] { id }, state => state.position.x = 7);
            Assert.IsFalse(document.CanRedo);
        }

        [Test]
        public void MovingASliderIsOneChange()
        {
            var document = new MapDocument(MapDocument.NewMap("Test"), null);
            var id = document.Objects.Keys.First();
            var before = document.Objects[id].color;
            for (var i = 0; i < 20; i++) document.Edit(new[] { id }, state => state.color = Color.Lerp(Color.black, Color.white, i / 20f), "color");
            document.Undo();
            Assert.AreEqual(before, document.Objects[id].color);
            Assert.IsFalse(document.CanUndo);
        }

        [Test]
        public void MapHasALimit()
        {
            var document = new MapDocument(new MapData(), null);
            Assert.AreEqual(MapData.MostObjects, document.Add(Enumerable.Repeat(new MapObject(), MapData.MostObjects).ToArray()).Length);
            Assert.IsEmpty(document.Add(new[] { new MapObject() }));
        }
    }
}
