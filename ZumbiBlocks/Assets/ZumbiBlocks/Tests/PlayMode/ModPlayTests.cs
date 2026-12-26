using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Tests
{
    /// <summary>Mods in the menu, in a match and between the players of a match.</summary>
    public class ModPlayTests : MatchTest
    {
        const string RedGun = "red-guns.RedGun";

        ModWorkshop workshop;

        static GameSession Session => GameSession.Instance;

        [SetUp]
        public void CreateFolder() => workshop = new ModWorkshop();

        [TearDown]
        public void DeleteFolder() => workshop.Dispose();

        /// <summary>Installs a mod with a new weapon and one that only changes a text.</summary>
        void Install()
        {
            var folder = workshop.WriteCode("red-guns", @"public override void OnContent(ModContent content)
            {
                var gun = content.AddItem<FirearmDefinition>(""RedGun"", ""AK47"");
                gun.DisplayName = ""Red Gun"";
                gun.Damage = 77;
                content.SetSkin(gun, Files.Picture(""red.png""));
            }");
            var picture = new Texture2D(8, 8);
            picture.SetPixels(Enumerable.Repeat(Color.red, 64).ToArray());
            File.WriteAllBytes(Path.Combine(folder, "red.png"), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
            workshop.WriteCode("other-words", "public override void OnContent(ModContent content) => content.SetText(\"en\", \"menu.exit\", \"Run away\");", ", \"clientSide\": true");
        }

        void AddSource()
        {
            ModLibrary.Sources.Add(new FolderSource(workshop.Mods, workshop.Cache));
            ModLibrary.Reload();
            foreach (var mod in ModLibrary.All) Assert.IsNull(mod.Problem, mod.Problem?.Message);
        }

        static ModPackage Find(string id) => ModLibrary.All.First(mod => mod.Manifest.Id == id);

        static IEnumerator OpenMenu()
        {
            yield return LeaveToMenu();
            yield return Press("menu.back");
        }

        static IEnumerator Play()
        {
            Assert.IsTrue(Session.StartSolo());
            yield return Until(() => Player != null && Player.IsAlive, 20, "the player");
        }

        [UnityTest]
        public IEnumerator ModItemIsUsedInAMatch()
        {
            yield return OpenMenu();
            var count = Items.Items.Count;
            Install();
            AddSource();
            Assert.AreEqual(count + 1, Items.Items.Count);
            Assert.AreEqual("red-guns", ModLibrary.Required.Single().id);
            yield return null;
            Assert.IsTrue(Screen.Query<Button>().ToList().Any(button => button.text == "Run away"));

            ProfileStore.Current.loadout[0] = RedGun;
            yield return Play();
            yield return Tap(Key.Digit1);
            yield return Seconds(1.5f);
            var gun = (FirearmDefinition)Player.Arms.Inventory.CurrentDefinition;
            Assert.AreEqual(RedGun, gun.Key);
            Assert.AreEqual(77, gun.Damage);
            Assert.AreEqual("red", Player.GetComponentsInChildren<MeshRenderer>().Select(part => part.sharedMaterial.mainTexture).First(texture => texture != null && texture.name == "red").name);
            var loaded = Player.Arms.Inventory.Current.loaded;
            yield return Click();
            Assert.Less(Player.Arms.Inventory.Current.loaded, loaded);
        }

        [UnityTest]
        public IEnumerator PatchesChangeHowTheGameWorks()
        {
            yield return OpenMenu();
            workshop.CopyExample("endless-hunt");
            workshop.WriteCode("small-waves", @"public override void OnContent(ModContent content)
            {
                (content.Game.Match.firstWaveZombies, content.Game.Match.zombiesLeftForNextWave) = (4, 0);
                (content.Game.Zombie.riseTime, content.Game.Zombie.frontSight, content.Game.Zombie.backSight) = (1, 0, 0);
            }");
            AddSource();
            yield return Play();
            MatchController.Instance.Begin();
            var zombies = ZombieDirector.Instance.Zombies;
            yield return Until(() => zombies.Count == 1, 5, "the first zombie");
            yield return Seconds(1.5f);
            Assert.AreEqual(1, zombies.Count);
            yield return Until(() => zombies.Count == 4, 8, "the whole wave");
            Assert.AreEqual(1, MatchController.Instance.Wave);
            yield return Seconds(1.5f);
            foreach (var zombie in zombies) Assert.AreSame(Player, zombie.Target);
        }

        [UnityTest]
        public IEnumerator BossFightsAndLeavesLoot()
        {
            yield return OpenMenu();
            workshop.CopyExample("brute");
            AddSource();
            yield return Play();
            MatchController.Instance.Begin();
            yield return Seconds(.2f);
            Player.Motor.Teleport(ClearSpot());
            yield return Seconds(.5f);
            var kind = GameContent.Active.ZombieKinds.Single();
            var boss = ZombieDirector.Instance.Spawn(5, kind, Player.transform.position + Vector3.forward * 4);
            Assert.IsNotNull(boss);
            Assert.AreEqual(kind.size, boss.transform.localScale.y);
            Assert.IsTrue(IsShown(Texts.Get("brute.name")), "The bar of the boss is missing");
            Assert.Greater(boss.Health, 1000);
            boss.StateTime = 60;
            yield return Until(() => boss.IsControlled, 6, "a special attack");
            yield return Until(() => Player.Health < 100, 6, "the attack to hurt");
            Player.Health = 100;

            // It cannot lose its head by a few hits, and the shots do not make it stumble.
            boss.TakeDamage(new DamageInfo { amount = 200, head = true, stagger = true, attacker = Player.OwnerClientId });
            Assert.AreNotEqual(ZombieState.Staggered, boss.State);
            Assert.Greater(boss.Health, 0);
            var money = PlayerSession.Local.Money;
            var items = GroundLabels.All.Count;
            boss.TakeDamage(new DamageInfo { amount = 100000, attacker = Player.OwnerClientId });
            Assert.IsFalse(boss.IsSpawned);
            Assert.GreaterOrEqual(PlayerSession.Local.Money, money + 200);
            yield return null;
            Assert.Greater(GroundLabels.All.Count, items);
            Assert.IsFalse(IsShown(Texts.Get("brute.name")));

            // The same object can be used again for a zombie of the usual kind.
            var next = ZombieDirector.Instance.Spawn(1, null, Player.transform.position + Vector3.forward * 6);
            Assert.AreEqual(Vector3.one, next.transform.localScale);
            yield return null;
            Assert.IsEmpty(next.GetComponents<ZombieAbility>());
        }

        /// <summary>Open ground of the city, far from anything that stops a zombie.</summary>
        static Vector3 ClearSpot()
        {
            foreach (var area in UnityEngine.Object.FindObjectsByType<SpawnArea>())
                if (area.Kind == SpawnKind.Supply && !Physics.CheckBox(area.transform.position + Vector3.up * 2.5f, new Vector3(9, 1.5f, 9), Quaternion.identity, GameLayers.WorldMask)) return area.transform.position;
            Assert.Fail("The city has no open ground");
            return default;
        }

        [UnityTest]
        public IEnumerator ModSpawnsItsOwnNetworkObjects()
        {
            var known = NetworkManager.Singleton.NetworkConfig.Prefabs.Prefabs.Count;
            yield return OpenMenu();
            workshop.WriteCode("lamp-mod", @"public static GameObject Prefab;
            public override void OnLoad()
            {
                Prefab = Files.Template(GameContent.Original.Items.Find(""AK47"").Model, ""Totem"");
                SpawnablePrefabs.Add(Prefab, ""lamp-mod.Totem"");
                GameEvents.MatchLoaded += OnMatch;
            }
            public override void OnUnload() => GameEvents.MatchLoaded -= OnMatch;
            void OnMatch() => Files.Text(""mod.json"");");
            AddSource();
            var prefab = (GameObject)AppDomain.CurrentDomain.GetAssemblies().Last(assembly => assembly.GetName().Name == "lamp-mod").GetType("TestMod").GetField("Prefab").GetValue(null);
            yield return Play();
            var totem = UnityEngine.Object.Instantiate(prefab, Player.transform.position, Quaternion.identity);
            totem.GetComponent<NetworkObject>().Spawn(true);
            Assert.IsTrue(totem.activeInHierarchy && totem.GetComponent<NetworkObject>().IsSpawned);
            Assert.IsTrue(NetworkManager.Singleton.NetworkConfig.Prefabs.Contains(prefab));
            Assert.IsFalse(NetworkManager.Singleton.NetworkConfig.ForceSamePrefabs, "Players without the mod would not learn that they need it");
            yield return OpenMenu();
            ModLibrary.SetOn(Find("lamp-mod"), false);
            yield return null;
            yield return Play();
            Assert.AreEqual(known, NetworkManager.Singleton.NetworkConfig.Prefabs.Prefabs.Count);
        }

        [UnityTest]
        public IEnumerator TurningAModOffKeepsItsItems()
        {
            yield return OpenMenu();
            var original = GameContent.Active;
            Install();
            AddSource();
            ProfileStore.Current.loadout[0] = RedGun;
            yield return Press("menu.mods");
            Assert.IsTrue(IsShown("red-guns"));
            Assert.IsTrue(IsShown(Texts.Get("mods.warning")));
            var mod = Find("red-guns");
            ModLibrary.SetOn(mod, false);
            yield return null;
            Assert.IsNull(Items.Find(RedGun));
            Assert.AreEqual("", ModLibrary.Fingerprint);
            Assert.AreEqual(RedGun, ProfileStore.Current.loadout[0]);
            ModLibrary.SetOn(mod, true);
            Assert.IsNotNull(Items.Find(RedGun));
            ModLibrary.Sources.Clear();
            ModLibrary.Reload();
            Assert.AreSame(original, GameContent.Active);
        }

        [UnityTest]
        public IEnumerator BrokenModLeavesTheOthersAlone()
        {
            yield return OpenMenu();
            Install();
            workshop.WriteCode("a-broken", "public override void OnContent(ModContent content) => throw new Exception(\"Boom\");");
            workshop.WriteCode("b-child", "", ", \"requires\": [\"a-broken\"]");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Boom"));
            ModLibrary.Sources.Add(new FolderSource(workshop.Mods, workshop.Cache));
            ModLibrary.Reload();
            Assert.AreEqual("mods.error.code", Find("a-broken").Problem.TextKey);
            Assert.AreEqual("mods.error.needs", Find("b-child").Problem.TextKey);
            Assert.IsNotNull(Items.Find(RedGun));
            Assert.AreEqual(2, ModLibrary.Active.Count);
        }

        [UnityTest]
        public IEnumerator PageOfOptionsIsFilledByTheMod()
        {
            yield return OpenMenu();
            workshop.WriteCode("options-mod", "public override void OnOptions(UnityEngine.UIElements.VisualElement page) => page.Add(new UnityEngine.UIElements.Label(\"My choice\"));");
            AddSource();
            yield return Press("menu.mods");
            var button = Screen.Query<Button>(className: "mod-switch").ToList().First(other => other.text == Texts.Get("menu.options"));
            using (var press = NavigationSubmitEvent.GetPooled())
            {
                press.target = button;
                button.SendEvent(press);
            }
            yield return null;
            Assert.IsTrue(IsShown("My choice"));
        }

        [UnityTest]
        public IEnumerator MatchTellsWhichModsAreMissing()
        {
            yield return OpenMenu();
            var wanted = new[] { new ModReference { id = "red-guns", name = "Red Guns", version = "3", hash = "0123456789abcdef" } };
            Session.Join(new SessionInfo { address = "127.0.0.1", port = 50999, name = "Modded", mods = wanted }, "");
            yield return Until(() => Session.State == SessionState.Menu && IsShown("Red Guns 3"), 5, "the list of mods");
            Assert.AreEqual(GameSession.ModsError, Session.LastError);
            Assert.IsTrue(Shows(Texts.Get("mods.absent")));
            // Another version of the mod is not enough.
            Install();
            AddSource();
            yield return null;
            Assert.IsTrue(Shows(Texts.Get("mods.have", "3")));
            Assert.AreEqual(1, ModLibrary.TryUse(wanted).Count);
        }

        static bool Shows(string part) => Screen.Query<Label>().ToList().Any(label => label.text.Contains(part));

        [UnityTest]
        public IEnumerator ModsOfTheHostAreUsedUntilTheEndOfTheMatch()
        {
            yield return OpenMenu();
            Install();
            workshop.WriteCode("fast-legs", "public override void OnContent(ModContent content) => content.Game.Player.walkSpeed = 50;");
            AddSource();
            var red = Find("red-guns");
            var fast = Find("fast-legs");
            var wanted = new[] { red.Reference };

            // The code of a mod that the player turned off never runs for a host.
            ModLibrary.SetOn(red, false);
            Assert.AreEqual(red.Reference, ModLibrary.TryUse(wanted).Single());
            Assert.IsFalse(red.IsRunning || ModLibrary.IsGuest);

            ModLibrary.SetOn(red, true);
            Assert.IsEmpty(ModLibrary.TryUse(wanted));
            Assert.IsTrue(ModLibrary.IsGuest);
            Assert.AreEqual(ModList.Fingerprint(wanted), ModLibrary.Fingerprint);
            Assert.IsFalse(fast.IsRunning);
            Assert.AreEqual(GameContent.Original.Player.walkSpeed, GameContent.Active.Player.walkSpeed);
            // Changes that only this player sees stay.
            Assert.AreEqual("Run away", Texts.Get("menu.exit"));

            ModLibrary.UseOwn();
            Assert.AreEqual(50, GameContent.Active.Player.walkSpeed);

            // A host without mods turns the ones of the guest off.
            Assert.IsEmpty(ModLibrary.TryUse(Array.Empty<ModReference>()));
            Assert.IsNull(Items.Find(RedGun));
            ModLibrary.UseOwn();
            Assert.IsNotNull(Items.Find(RedGun));
        }

        [UnityTest]
        public IEnumerator PiecesOfAModMakeItNecessary()
        {
            yield return OpenMenu();
            workshop.CopyExample("container-port");
            AddSource();
            Assert.IsEmpty(ModLibrary.Required, "Its map only counts when it is played");
            var map = MapLibrary.Find("container-port/port");
            Assert.IsTrue(map.IsPlayable, map.Problem?.Message);
            Assert.AreEqual("Container Port", map.Origin);
            Assert.IsTrue(Session.StartSolo(map));
            Assert.AreEqual("container-port", ModLibrary.Required.Single().id);
            yield return Until(() => Player != null && Player.IsAlive, 20, "the player");
            yield return LeaveToMenu();
            Assert.IsEmpty(ModLibrary.Required);
            ModLibrary.SetOn(Find("container-port"), false);
            Assert.IsNull(MapLibrary.Find("container-port/port"));
        }
    }
}
