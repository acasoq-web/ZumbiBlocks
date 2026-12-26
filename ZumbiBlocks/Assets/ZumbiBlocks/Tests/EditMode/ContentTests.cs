using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.InputSystem;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Tests
{
    /// <summary>Checks that the data assets are complete and agree with the code.</summary>
    public class ContentTests
    {
        const string Root = "Assets/ZumbiBlocks/";

        static GameContent Content => GameContent.Active;

        [Test]
        public void EveryItemHasAModelAnIconAndAHoldClip()
        {
            foreach (var item in Content.Items.Items)
            {
                Assert.IsNotNull(item.Model, item.Key);
                Assert.IsNotNull(item.Icon, item.Key);
                Assert.IsTrue(Content.Clips.Contains(item.HoldClip), item.Key);
            }
        }

        [Test]
        public void EveryFirearmCanBeAimedAndReloaded()
        {
            foreach (var gun in Content.Items.Items.OfType<FirearmDefinition>())
            {
                var parts = gun.Model.GetComponentsInChildren<Transform>().Select(part => part.name).ToArray();
                Assert.IsTrue(parts.Any(name => name.EndsWith("_Muzzle")), gun.Key + " has no muzzle");
                Assert.IsTrue(parts.Any(name => name.EndsWith("_SightAnchor")), gun.Key + " has no sight");
                Assert.IsTrue(parts.Any(name => name.EndsWith("_SightFront")), gun.Key + " has no front sight");
                Assert.Greater(gun.MagazineSize, 0, gun.Key);
                Assert.Greater(gun.ReloadRounds, 0, gun.Key);
                Assert.IsNotNull(gun.ShotSound, gun.Key);
            }
        }

        [Test]
        public void SellingNeverMakesAProfit()
        {
            foreach (var item in Content.Items.Shop)
            {
                Assert.Greater(item.Price, 0, item.Key);
                Assert.LessOrEqual(item.SellPrice, item.Price, item.Key);
            }
        }

        [Test]
        public void StartingItemsExist()
        {
            foreach (var key in ProfileStore.StartingItems) Assert.IsNotNull(Content.Items.Find(key), key);
        }

        [Test]
        public void EveryTextIsTranslated()
        {
            foreach (var language in Texts.Languages.ToArray())
            {
                Texts.Load(Content.Texts.text, language);
                foreach (Match entry in Regex.Matches(Content.Texts.text, "\"key\": \"([^\"]+)\""))
                    Assert.IsNotEmpty(Texts.Get(entry.Groups[1].Value), $"{language} {entry.Groups[1].Value}");
            }
        }

        [Test]
        public void EveryTextUsedByTheCodeExists()
        {
            var known = Regex.Matches(Content.Texts.text, "\"key\": \"([^\"]+)\"").Select(match => match.Groups[1].Value).ToHashSet();
            var groups = known.Select(key => key.Split('.')[0]).Distinct();
            var pattern = $"\"((?:{string.Join("|", groups)})\\.[a-z.]+[a-z])\"";
            foreach (var file in Directory.GetFiles(Root + "Scripts", "*.cs", SearchOption.AllDirectories))
                foreach (Match match in Regex.Matches(File.ReadAllText(file), pattern))
                    Assert.IsTrue(known.Contains(match.Groups[1].Value), $"{match.Groups[1].Value} in {file}");
        }

        [Test]
        public void EveryNetworkObjectHasItsOwnId()
        {
            var ids = AssetDatabase.FindAssets("t:Prefab", new[] { Root + "Prefabs" })
                .Select(id => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id)))
                .Where(prefab => prefab.GetComponent("NetworkObject") != null)
                .Select(prefab => new SerializedObject(prefab.GetComponent("NetworkObject")).FindProperty("GlobalObjectIdHash").uintValue).ToArray();
            Assert.IsNotEmpty(ids);
            CollectionAssert.DoesNotContain(ids, 0);
            CollectionAssert.AllItemsAreUnique(ids);
        }

        /// <summary>A model that only changes its colour must be one file with several materials.</summary>
        [Test]
        public void NoModelIsStoredTwice()
        {
            var models = AssetDatabase.FindAssets("t:Model", new[] { Root + "Art" }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Select(path => (path, shape: Shape(path))).Where(model => model.shape.Length > 0).GroupBy(model => model.shape);
            foreach (var group in models)
                Assert.AreEqual(1, group.Count(), string.Join(", ", group.Select(model => model.path)));
        }

        static string Shape(string path) => string.Join("|", AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()
            .Select(mesh => string.Join(" ", mesh.vertices.Select(point => point.ToString("F3")))).OrderBy(points => points));

        [Test]
        public void CharactersWithTheSameColoursShareAMaterial()
        {
            var plain = Content.Ragdoll.GetComponent<CharacterRig>().Body.sharedMaterial;
            var first = TintedMaterials.Body(plain, Color.red, Color.blue);
            Assert.AreSame(first, TintedMaterials.Body(plain, Color.red, Color.blue));
            Assert.AreNotSame(first, TintedMaterials.Body(plain, Color.red, Color.green));
            Assert.AreNotSame(plain, first);
        }

        [Test]
        public void ThereIsDarknessAtNightAndLightAtNoon()
        {
            Assert.Less(Content.Match.daylight.Evaluate(0), .1f);
            Assert.Greater(Content.Match.daylight.Evaluate(.5f), .9f);
        }

        [Test]
        public void WavesGetHarder()
        {
            Assert.Greater(Content.Match.ZombiesInWave(10), Content.Match.ZombiesInWave(1));
            Assert.Greater(Content.Match.KillReward(10), Content.Match.KillReward(1));
            Assert.GreaterOrEqual(Content.Zombie.HealthAt(10), Content.Zombie.HealthAt(1));
        }

        [Test]
        public void DeployablesStandOnTheGround()
        {
            foreach (var item in Content.Items.Items.OfType<DeployableDefinition>())
            {
                var preview = item.PreviewModel.GetComponentsInChildren<Renderer>().Min(part => part.bounds.min.y) + item.PreviewOffset.y;
                var placed = item.PlacedPrefab.GetComponentsInChildren<Renderer>().Min(part => part.bounds.min.y);
                Assert.AreEqual(0, preview, .01f, item.Key + " preview");
                Assert.AreEqual(0, placed, .01f, item.Key);
            }
        }

        [Test]
        public void InterfaceReadsTheControlsOfTheGame()
        {
            var controls = InputSystem.actions;
            Assert.IsNotNull(controls, "No project-wide input actions are set in the project settings.");
            Assert.AreEqual(Root + "Data/GameControls.inputactions", AssetDatabase.GetAssetPath(controls));
            foreach (var action in new[] { "Point", "Navigate", "Submit", "Cancel", "Click", "MiddleClick", "RightClick", "ScrollWheel" })
                Assert.IsNotNull(controls.FindAction("UI/" + action), action);
        }

        [Test]
        public void TheGameHasItsOwnIcon()
        {
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            Assert.AreEqual(Root + "UI/Icons/UI_GameIcon.png", AssetDatabase.GetAssetPath(icons.FirstOrDefault()));
        }

        [Test]
        public void ProjectLayersMatchTheCode()
        {
            foreach (var (index, name) in GameLayers.All)
            {
                Assert.AreEqual(name, LayerMask.LayerToName(index));
                for (var other = 0; other < 32; other++)
                {
                    var collide = GameLayers.Collisions.Contains((index, other)) || GameLayers.Collisions.Contains((other, index));
                    Assert.AreEqual(collide, !Physics.GetIgnoreLayerCollision(index, other), name + " and layer " + other);
                }
            }
        }
    }
}
