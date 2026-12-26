using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Editor;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Tests
{
    public class ModTests
    {
        ModWorkshop workshop;

        static GameContent Content => GameContent.Original;

        [SetUp]
        public void CreateFolder()
        {
            Texts.Load(Content.Texts.text, "en");
            workshop = new ModWorkshop();
        }

        [TearDown]
        public void DeleteFolder() => workshop.Dispose();

        // ---------------------------------------------------------------- helpers

        /// <summary>Changes the content like the code of a mod, checks the result and frees it.</summary>
        static void Compose(string folder, Action<ModContent> change, Action<GameContent> check = null)
        {
            var mod = new ModPackage(folder);
            var result = new ModComposition(Content);
            try
            {
                change(new ModContent(mod, result));
                result.Content.Refresh();
                check?.Invoke(result.Content);
            }
            finally
            {
                result.Release();
                mod.Release();
            }
        }

        static void Run(string folder, Action<ModPackage, GameContent> check)
        {
            var mod = new ModPackage(folder);
            var result = new ModComposition(Content);
            try
            {
                Assert.IsNull(mod.Problem, mod.Problem?.Message);
                Assert.IsTrue(mod.Start() && mod.Apply(result), mod.Problem?.Message);
                result.Content.Refresh();
                check(mod, result.Content);
            }
            finally
            {
                mod.Stop();
                result.Release();
                mod.Release();
            }
        }

        string WriteModel(string id, byte[] bytes)
        {
            var folder = workshop.Write(id);
            File.WriteAllBytes(Path.Combine(folder, "gun.glb"), bytes);
            return folder;
        }

        // ---------------------------------------------------------------- manifests and files

        [Test]
        public void ManifestIsRead()
        {
            var mod = new ModPackage(workshop.Write("night-mod", ("maps/a.json", "{}")));
            Assert.IsNull(mod.Problem);
            Assert.AreEqual("night-mod", mod.Manifest.Id);
            Assert.AreEqual("2", mod.Reference.version);
            Assert.AreEqual(16, mod.Reference.hash.Length);
            Assert.IsTrue(mod.HasMaps && !mod.HasCode && mod.IsClientSide);
        }

        [TestCase("{ \"id\": \"A b\" }", "mods.error.id")]
        [TestCase("{ \"id\": \"../up\" }", "mods.error.id")]
        [TestCase("{ \"id\": \"good-id\", \"requires\": 5 }", "mods.error.requires")]
        [TestCase("{ \"id\": \"good-id\", \"clientSide\": \"yes\" }", "file.error.bool")]
        [TestCase("{ \"id\": \"good-id\", \"versoin\": 1 }", "file.error.similar")]
        [TestCase("{ \"id\": ", "file.error.json")]
        public void InvalidManifestIsExplained(string text, string problem) =>
            Assert.AreEqual(problem, new ModPackage(workshop.Write("bad", ("mod.json", text))).Problem?.TextKey);

        [Test]
        public void ModWithoutEffectIsExplained()
        {
            Assert.AreEqual("mods.error.empty", new ModPackage(workshop.Write("empty-mod")).Problem.TextKey);
            Assert.AreEqual("mods.error.source", new ModPackage(workshop.Write("raw-mod", ("Source/A.cs", "class A { }"))).Problem.TextKey);
        }

        [Test]
        public void MarkupIsRemovedFromNames() => Assert.AreEqual("size=999 Big", Texts.Clean("<size=999>Big\n", 40).Replace("  ", " "));

        [Test]
        public void HashFollowsTheContentOnly()
        {
            var manifest = ("mod.json", "{ \"id\": \"hash-mod\" }");
            var folder = workshop.Write("hash-mod", manifest, ("maps/a.json", "{ }"), ("Mod.dll", "code"));
            var first = new ModPackage(folder).Reference.hash;
            File.WriteAllText(Path.Combine(folder, "README.txt"), "notes");
            File.WriteAllBytes(Path.Combine(folder, "preview.png"), new byte[] { 1, 2, 3 });
            workshop.Write("hash-mod", manifest, ("Source/A.cs", "class A { }"));
            Assert.AreEqual(first, new ModPackage(folder).Reference.hash);
            File.WriteAllText(Path.Combine(folder, "maps/a.json"), "{  }");
            Assert.AreNotEqual(first, new ModPackage(folder).Reference.hash);
        }

        [Test]
        public void ZipFileIsTheSameModAsItsFolder()
        {
            var folder = workshop.Write("zip-mod", ("maps/a.json", "{ }"));
            var archives = Path.Combine(workshop.Root, "archives");
            Directory.CreateDirectory(archives);
            ModKit.Pack(folder, Path.Combine(archives, "any name.zip"));
            var found = new FolderSource(archives, workshop.Cache).FindFolders().Select(path => new ModPackage(path)).Single();
            Assert.IsNull(found.Problem);
            Assert.AreEqual(new ModPackage(folder).Reference, found.Reference);
        }

        [Test]
        public void ZipFileCannotWriteOutsideItsFolder()
        {
            using (var zip = ZipFile.Open(Path.Combine(workshop.Mods, "evil.zip"), ZipArchiveMode.Create))
                using (var writer = new StreamWriter(zip.CreateEntry("../../escaped.json").Open()))
                    writer.Write("{}");
            var found = new FolderSource(workshop.Mods, Path.Combine(workshop.Cache, "inner")).FindFolders().ToList();
            Assert.IsFalse(Directory.GetFiles(workshop.Root, "escaped.json", SearchOption.AllDirectories).Any());
            Assert.IsTrue(found.All(path => new ModPackage(path).Problem != null));
        }

        // ---------------------------------------------------------------- lists

        [Test]
        public void ModListTravelsAsText()
        {
            var mods = new[] { "one-mod", "two-mod" }.Select(id => new ModPackage(workshop.Write(id, ("maps/a.json", "{}"))).Reference).ToArray();
            var copy = ModList.Read(ModList.Write(mods));
            CollectionAssert.AreEqual(mods, copy);
            Assert.AreEqual(ModList.Fingerprint(mods), ModList.Fingerprint(copy));
            Assert.AreNotEqual(ModList.Fingerprint(mods), ModList.Fingerprint(mods.Take(1).ToArray()));
            Assert.AreEqual("", ModList.Fingerprint(Array.Empty<ModReference>()));
        }

        [TestCase("")]
        [TestCase("no list")]
        [TestCase("{\"mods\":[{\"id\":\"<b>\",\"hash\":\"0123456789abcdef\"}]}")]
        [TestCase("{\"mods\":[{\"id\":\"good-id\",\"hash\":\"short\"}]}")]
        public void InvalidListIsRefused(string text) => Assert.IsNull(ModList.Read(text));

        // ---------------------------------------------------------------- content

        [Test]
        public void NewItemStartsAsACopy()
        {
            var original = (FirearmDefinition)Content.Items.Find("AK47");
            Compose(workshop.Write("guns"), content =>
            {
                var item = content.AddItem<FirearmDefinition>("Heavy", "AK47");
                item.Damage = 80;
                content.SetMapWeight(item, 9);
            }, game =>
            {
                var item = (FirearmDefinition)game.Items.Find("guns.Heavy");
                Assert.AreEqual("Heavy", item.DisplayName);
                Assert.AreEqual(80, item.Damage);
                Assert.AreEqual(original.MagazineSize, item.MagazineSize);
                Assert.AreEqual(Content.Items.Items.Count, item.Id);
                Assert.IsTrue(game.Items.Shop.Contains(item));
                Assert.AreEqual(9, game.Match.mapItems.entries.Single(entry => entry.item == item).weight);
                Assert.AreSame(original.Model, item.Model);
            });
            Assert.IsNull(Content.Items.Find("guns.Heavy"));
        }

        [Test]
        public void ChangesDoNotTouchTheOriginal()
        {
            string State() => string.Join("\n", Content.Items.Items.Cast<UnityEngine.Object>().Concat(Content.Sounds).Concat(new UnityEngine.Object[]
                { Content, Content.Player, Content.Zombie, Content.Match, Content.Appearance, Content.Pieces, Content.Items, Content.Clips }).Select(asset => JsonUtility.ToJson(asset)));
            var before = State();
            Compose(workshop.Write("changes-mod"), content =>
            {
                var game = content.Game;
                game.Player.walkSpeed = 9;
                game.Zombie.damage = Vector2.one;
                game.Match.mapItems.entries.Clear();
                game.Match.daylight = AnimationCurve.Constant(0, 1, 0);
                game.Appearance.ZombieSkins[0] = Color.blue;
                content.Item<FirearmDefinition>("AK47").Damage = 1;
                content.SetForSale(content.Item("AK47"), false);
                content.Sound(SoundNames.Footstep).Volume = 0;
                content.AddPiece("Thing", content.Item("AK47").Model, "Thing");
                content.AddClip(new AnimationClip { name = ClipNames.ZombieRun }, 5);
                content.AddZombie("Boss").tuning.health = 5000;
            }, game =>
            {
                Assert.AreEqual(1, ((FirearmDefinition)game.Items.Find("AK47")).Damage);
                Assert.IsFalse(game.Items.Shop.Any(item => item.Key == "AK47"));
                Assert.AreEqual(5, game.Clips.SpeedOf(game.Clips.IndexOf(ClipNames.ZombieRun)));
                Assert.AreEqual(5000, game.ZombieKindOf(1).tuning.health);
                Assert.AreSame(game.Zombie, game.ZombieKindOf(0).tuning);
            });
            Assert.AreEqual(before, State());
            Assert.IsEmpty(Content.ZombieKinds);
            Assert.IsEmpty(Content.TextPatches);
        }

        [Test]
        public void KindsOfZombiesShareAWave()
        {
            Compose(workshop.Write("kinds-mod"), content =>
            {
                (content.AddZombie("Rare").share, content.AddZombie("Late").share) = (.25f, .5f);
                content.Game.ZombieKinds[1].firstWave = 3;
            }, game =>
            {
                Assert.AreEqual(1, game.PickZombieKind(1, .2f));
                Assert.AreEqual(0, game.PickZombieKind(1, .3f));
                Assert.AreEqual(2, game.PickZombieKind(3, .3f));
                Assert.AreEqual(0, game.PickZombieKind(3, .8f));
            });
            Assert.AreEqual(0, Content.PickZombieKind(5, 0));
        }

        static readonly (string problem, Action<ModContent> change)[] mistakes =
        {
            ("file.error.similar", content => content.Item("AK48")),
            ("mods.error.item", content => content.Item("Spaceship")),
            ("mods.error.kind", content => content.Item<MeleeDefinition>("AK47")),
            ("mods.error.twice", content => { content.AddZombie("Boss"); content.AddZombie("Boss"); }),
            ("mods.error.sound", content => content.Sound("Beethoven")),
            ("mods.error.texture", content => content.ReplaceTexture("Spaceship", null)),
            ("mods.error.braces", content => content.SetText("en", "menu.start", "{9}")),
            ("file.error.missing", content => content.LoadTexts("en", "texts.json"))
        };

        [Test]
        public void MistakesAreExplained([NUnit.Framework.Range(0, 7)] int index)
        {
            var folder = workshop.Write("wrong-mod");
            Assert.AreEqual(mistakes[index].problem, Assert.Throws<ContentException>(() => Compose(folder, mistakes[index].change)).TextKey);
        }

        [Test]
        public void NewLanguageIsAdded()
        {
            Compose(workshop.Write("french-mod", ("fr.json", "{ \"menu.start\": \"Jouer\" }")), content => content.LoadTexts("fr", "fr.json"), game =>
            {
                Texts.Load(game.Texts.text, "fr", game.TextPatches);
                Assert.AreEqual("fr", Texts.Language);
                Assert.AreEqual("Jouer", Texts.Get("menu.start"));
                // Texts without a translation use the first language.
                Assert.AreEqual("Options", Texts.Get("menu.options"));
            });
        }

        // ---------------------------------------------------------------- code

        const string PatchedDamage = "[HarmonyPatch(typeof(ZombieTuning), \"HealthAt\")] static class Patch { static void Postfix(ref float __result) => __result = 1234; }";

        [Test]
        public void CodeChangesTheGameUntilItStops()
        {
            var folder = workshop.WriteCode("code-mod", "public override void OnLoad() => Application.targetFrameRate = 77; public override void OnUnload() => Application.targetFrameRate = -1;"
                + "public override void OnContent(ModContent content) => content.Game.Player.walkSpeed = 8;", "", PatchedDamage);
            var health = Content.Zombie.HealthAt(1);
            Run(folder, (mod, game) =>
            {
                Assert.IsTrue(mod.HasCode && !mod.IsClientSide && !mod.HasOptions);
                Assert.AreEqual(77, Application.targetFrameRate);
                Assert.AreEqual(8, game.Player.walkSpeed);
                Assert.AreEqual(1234, Content.Zombie.HealthAt(1));
            });
            Assert.AreEqual(-1, Application.targetFrameRate);
            Assert.AreEqual(health, Content.Zombie.HealthAt(1));
        }

        [Test]
        public void ErrorOfTheCodeIsAProblemOfTheMod([Values("OnLoad()", "OnContent(ModContent content)")] string method)
        {
            var mod = new ModPackage(workshop.WriteCode(method.StartsWith("OnLoad") ? "crash-load" : "crash-content", $"public override void {method} => throw new Exception(\"Boom\");", "", PatchedDamage));
            var result = new ModComposition(Content);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new Regex("Boom"));
            Assert.IsFalse(mod.Start() && mod.Apply(result));
            Assert.AreEqual("mods.error.code", mod.Problem.TextKey);
            StringAssert.Contains("Boom", mod.Problem.Message);
            mod.Stop();
            result.Release();
            Assert.AreNotEqual(1234, Content.Zombie.HealthAt(1));
        }

        [Test]
        public void NewVersionOfTheCodeIsUsed()
        {
            foreach (var speed in new[] { 5, 6 })
                Run(workshop.WriteCode("new-code", $"public override void OnContent(ModContent content) => content.Game.Player.walkSpeed = {speed};"), (_, game) => Assert.AreEqual(speed, game.Player.walkSpeed));
        }

        [Test]
        public void PageOfOptionsIsNoticed() => Run(workshop.WriteCode("options-mod",
            "[Serializable] public class Options { public int count = 3; } public override void OnOptions(UnityEngine.UIElements.VisualElement page) { }"), (mod, _) => Assert.IsTrue(mod.HasOptions));

        // ---------------------------------------------------------------- models and pictures

        [Test]
        public void EveryItemModelSurvivesTheFileFormat([Values("AK47", "Machete", "Bandage")] string key)
        {
            var original = Content.Items.Find(key) ?? Content.Items.Items.First(item => item is MeleeDefinition);
            Compose(WriteModel("model-mod", GlbWriter.ToBytes(original.Model)), content => content.SetModel(content.Item(original.Key), LoadGun(content)), game =>
            {
                var copy = game.Items.Find(original.Key).Model;
                Assert.AreNotSame(original.Model, copy);
                foreach (var part in original.Model.GetComponentsInChildren<Transform>().Skip(1))
                {
                    var twin = Array.Find(copy.GetComponentsInChildren<Transform>(true), other => other.name == part.name);
                    Assert.IsNotNull(twin, part.name);
                    Assert.Less(Vector3.Distance(original.Model.transform.InverseTransformPoint(part.position), copy.transform.InverseTransformPoint(twin.position)), .001f, part.name);
                }
                var (before, after) = (original.Model.GetComponentsInChildren<MeshFilter>(), copy.GetComponentsInChildren<MeshFilter>(true));
                Assert.AreEqual(before.Length, after.Length);
                Assert.AreEqual(before.Sum(part => part.sharedMesh.vertexCount), after.Sum(part => part.sharedMesh.vertexCount));
                CollectionAssert.AreEquivalent(original.Model.GetComponentsInChildren<MeshRenderer>().SelectMany(part => part.sharedMaterials),
                    copy.GetComponentsInChildren<MeshRenderer>(true).SelectMany(part => part.sharedMaterials));
                // The surfaces look outwards: triangles and normals agree.
                var mesh = after[0].sharedMesh;
                var (corners, points, normals) = (mesh.triangles, mesh.vertices, mesh.normals);
                var agree = Enumerable.Range(0, corners.Length / 3).Count(i => Vector3.Dot(
                    Vector3.Cross(points[corners[i * 3 + 1]] - points[corners[i * 3]], points[corners[i * 3 + 2]] - points[corners[i * 3]]), normals[corners[i * 3]]) >= 0);
                Assert.Greater(agree, corners.Length / 3 * .95f);
            });
        }

        ModFiles files;

        /// <summary>Loads the model through the files of a mod, like its code does.</summary>
        GameObject LoadGun(ModContent _) => (files = new ModPackage(Path.Combine(workshop.Mods, "model-mod")).Files).Model("gun.glb");

        [TearDown]
        public void FreeFiles()
        {
            files?.Release();
            files = null;
        }

        [Test]
        public void SightsOfAnotherModelAreMeasured()
        {
            var original = (FirearmDefinition)Content.Items.Find("AK47");
            Compose(WriteModel("model-mod", GlbWriter.ToBytes(original.Model)), content => content.SetModel(content.AddItem<FirearmDefinition>("Copy", "AK47"), LoadGun(content)), game =>
            {
                var gun = (FirearmDefinition)game.Items.Find("model-mod.Copy");
                Assert.IsTrue(gun.NeedsSights);
                gun.AimSight = SightAlignment.None;
                Assert.IsTrue(Gameplay.WeaponSights.Measure(game, gun));
                Assert.Less(Vector2.Distance(original.AimSight.eyeShift, gun.AimSight.eyeShift), .001f);
                Assert.Less(Quaternion.Angle(original.AimSight.armTurn, gun.AimSight.armTurn), .1f);
                // The magazine for the left hand comes from the same file and keeps its place.
                Assert.AreNotSame(original.SpareMagazine, gun.SpareMagazine);
                Assert.IsNotNull(gun.SpareMagazine.GetComponentInChildren<MeshFilter>(true));
                Assert.Less(Vector3.Distance(original.SparePosition, gun.SparePosition), .001f);
            });
        }

        /// <summary>Whatever is wrong with a model is reported as a problem of the file.</summary>
        [Test]
        public void DamagedModelIsExplained()
        {
            var good = GlbWriter.ToBytes(Content.Items.Find("AK47").Model);
            var random = new System.Random(7);
            // The description comes first, that is where a change does the most harm.
            var description = BitConverter.ToInt32(good, 12);
            for (var i = 0; i < 60; i++)
            {
                var bytes = (byte[])good.Clone();
                for (var change = 0; change < 3; change++) bytes[20 + random.Next(description)] = (byte)random.Next(32, 127);
                if (i % 5 == 0) Array.Resize(ref bytes, random.Next(1, bytes.Length));
                var loaded = new ModPackage(WriteModel("fuzz-mod", bytes)).Files;
                try
                {
                    loaded.Model("gun.glb");
                }
                catch (ContentException)
                {
                    // Some changes do no harm, the others have to end here.
                }
                loaded.Release();
            }
        }

        [Test]
        public void PictureSizeIsReadFromTheFile()
        {
            var picture = new Texture2D(37, 21);
            foreach (var bytes in new[] { picture.EncodeToPNG(), picture.EncodeToJPG() })
            {
                Assert.IsTrue(PictureSize.TryRead(bytes, out var width, out var height));
                Assert.AreEqual((37, 21), (width, height));
            }
            Assert.IsFalse(PictureSize.TryRead(new byte[64], out _, out _));
            UnityEngine.Object.DestroyImmediate(picture);
        }

        // ---------------------------------------------------------------- tools

        [Test]
        public void StarterModWorks()
        {
            var folder = ModStarter.Create(workshop.Mods, "Minha Arma!", "Ana", false);
            Assert.AreEqual("minha-arma", Path.GetFileName(folder));
            Assert.AreEqual("mods.error.source", new ModPackage(folder).Problem.TextKey);
            ModWorkshop.Compile(Path.Combine(folder, "MinhaArma.dll"), File.ReadAllText(Path.Combine(folder, "Source/MinhaArma.cs")));
            // Compilers leave copies beside the source.
            Directory.CreateDirectory(Path.Combine(folder, "Source/obj"));
            File.Copy(Path.Combine(folder, "MinhaArma.dll"), Path.Combine(folder, "Source/obj/MinhaArma.dll"));
            Run(folder, (mod, game) =>
            {
                Assert.AreEqual(1, mod.Running.Count);
                Assert.AreEqual("My Pistol", game.Items.Find("minha-arma.MyPistol").DisplayName);
            });
            var second = ModStarter.Create(workshop.Mods, "Minha Arma!", "Ana", true);
            Assert.AreEqual("minha-arma-2", new ModPackage(second).Manifest.Id);
            Assert.AreEqual("MinhaArma2", (string)JObject.Parse(File.ReadAllText(Path.Combine(second, "Source/MinhaArma2.asmdef")))["name"]);
        }

        static IEnumerable<string> Examples => Directory.Exists("ModExamples") ? Directory.GetDirectories("ModExamples").Select(Path.GetFileName) : Array.Empty<string>();

        [Test]
        public void ExampleWorks([ValueSource(nameof(Examples))] string example)
        {
            var folder = Path.Combine("ModExamples", example);
            // The code fits this version of the game, and so does the file that was made from it.
            var definition = Directory.GetFiles(Path.Combine(folder, "Source"), "*.asmdef").Single();
            ModWorkshop.Compile(Path.Combine(workshop.Root, "Check.dll"), Directory.GetFiles(Path.Combine(folder, "Source"), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText).ToArray());
            Assert.IsTrue(File.Exists(Path.Combine(folder, Path.GetFileNameWithoutExtension(definition) + ".dll")));
            File.Delete(Path.Combine(workshop.Root, "Check.dll"));
            var copy = workshop.CopyExample(example);
            Directory.Delete(Path.Combine(copy, "Source"), true);
            Run(copy, (mod, _) => Assert.IsTrue(mod.HasCode));
        }

        [Test]
        public void ExportedContentIsComplete()
        {
            var folder = Path.Combine(workshop.Root, "content");
            ModKit.Export(folder);
            foreach (var guide in new[] { "Modding.md", "Modding.pt-BR.md" })
            foreach (Match link in Regex.Matches(File.ReadAllText(Path.Combine(folder, guide)), @"\]\(([^)#]+)\)"))
                Assert.IsTrue(File.Exists(Path.Combine(folder, link.Groups[1].Value)) || link.Groups[1].Value.StartsWith("https://"), link.Value);
            foreach (var item in Content.Items.Items) Assert.IsTrue(File.Exists(Path.Combine(folder, "Models", item.Key + ".glb")), item.Key);
            Assert.IsTrue(File.Exists(Path.Combine(folder, "Textures/T_Palette.png")));
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(folder, "Sounds"), "*", SearchOption.AllDirectories));
            StringAssert.Contains("Start Game", File.ReadAllText(Path.Combine(folder, "Texts/en.json")));
            StringAssert.Contains("`Cue_Explosion`", File.ReadAllText(Path.Combine(folder, "Names.md")));
        }

        /// <summary>The code in the guide has to work with this version of the game.</summary>
        [TestCase("Modding.md")]
        [TestCase("Modding.pt-BR.md")]
        public void GuideIsCorrect(string name)
        {
            var guide = File.ReadAllText("Docs/" + name).Replace("\r\n", "\n");
            foreach (Match block in Regex.Matches(guide, "```json\n(.*?)```", RegexOptions.Singleline)) Assert.DoesNotThrow(() => JObject.Parse(block.Groups[1].Value));
            var classes = Regex.Matches(guide, "```csharp\n(using.*?)```", RegexOptions.Singleline).Select(block => block.Groups[1].Value).ToArray();
            Assert.IsNotEmpty(classes);
            ModWorkshop.Compile(Path.Combine(workshop.Root, "Guide.dll"), classes);
            foreach (Match cue in Regex.Matches(guide, "Cue_[A-Za-z_]+")) Assert.IsTrue(Content.Sounds.Any(sound => sound.name == cue.Value), cue.Value);
            foreach (var example in Examples) StringAssert.Contains($"`{example}`", guide);
        }

        /// <summary>Icons of the game show weapons with the front to the left and blades with the edge down.</summary>
        [TestCase(1, .3f, .1f, 1, 0, 0, TestName = "IconOfAFirearmPointsLeft")]
        [TestCase(.1f, .3f, 1, 0, 0, 1, TestName = "IconOfADeepModelPointsLeft")]
        [TestCase(.1f, 1, .05f, 0, 1, 0, TestName = "IconOfABladePointsLeft")]
        public void DrawnIconsPointLeft(float wide, float high, float deep, float x, float y, float z)
        {
            var view = IconPainter.ViewOf(new Bounds(Vector3.zero, new Vector3(wide, high, deep)));
            Assert.Less(Vector3.Distance(new Vector3(x, y, z), view * Vector3.left), .001f);
            var below = y > 0 ? Vector3.right : Vector3.down;
            Assert.Less(Vector3.Distance(below, view * Vector3.down), .001f);
        }
    }
}
