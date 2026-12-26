using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Tests;
using SessionState = ZumbiBlocks.Gameplay.SessionState;

namespace ZumbiBlocks.ModMenu.Tests
{
    public class ModMenuTests : MatchTest
    {
        static ModMenuRoot Mods => ModMenuRoot.Instance;
        static ModSettings Settings => Mods.Settings;
        static int ZombieCount => ZombieDirector.Instance.Zombies.Count;

        [UnitySetUp]
        public IEnumerator Prepare()
        {
            yield return RestartMenu();
            Settings.pauseWaves = true;
            Settings.ApplyTuning();
        }

        /// <summary>The menu lives longer than a match, so nothing may stay switched on for the next test.</summary>
        [UnityTearDown]
        public IEnumerator CleanUp() => RestartMenu();

        static IEnumerator RestartMenu()
        {
            if (Mods != null) Object.Destroy(Mods.gameObject);
            yield return null;
            new GameObject("Mod Menu").AddComponent<ModMenuRoot>();
            yield return null;
            yield return null;
        }

        static IEnumerator Aim(float pitch = -35)
        {
            Place(OpenPlace(), 0, pitch);
            yield return null;
            yield return null;
        }

        /// <summary>Assets reach a build through its assemblies, its scenes and the special folders.</summary>
        [UnityTest]
        public IEnumerator StaysOutOfBuilds()
        {
            var assemblies = CompilationPipeline.GetAssemblies(AssembliesType.Player).Select(assembly => assembly.name).ToArray();
            CollectionAssert.Contains(assemblies, "ZumbiBlocks.Gameplay");
            Assert.IsFalse(assemblies.Any(name => name.Contains("ModMenu")), "The menu would be compiled with the game");
            var files = AssetDatabase.FindAssets("", new[] { "Assets/ZumbiBlocks/ModMenu" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            CollectionAssert.IsNotEmpty(files);
            Assert.IsFalse(files.Any(file => file.Contains("/Resources") || file.Contains("/StreamingAssets")), "The build takes these folders whole");
            var used = AssetDatabase.GetDependencies(EditorBuildSettings.scenes.Select(scene => scene.path).ToArray());
            CollectionAssert.IsEmpty(used.Intersect(files), "A scene uses a file of the menu");
            yield break;
        }

        [UnityTest]
        public IEnumerator EveryButtonWorks()
        {
            yield return Aim();
            Mods.Window.Toggle();
            var pressed = 0;
            foreach (var page in Mods.Window.Pages.ToArray())
            {
                Mods.Window.Show(page);
                yield return null;
                foreach (var button in page.Root.Query<Button>().ToList())
                {
                    // Leaving ends the match of this test.
                    if (button.name is "match.restart" or "match.leave" or "view.picture") continue;
                    using (var press = NavigationSubmitEvent.GetPooled())
                    {
                        press.target = button;
                        button.SendEvent(press);
                    }
                    pressed++;
                    yield return null;
                }
                foreach (var slider in page.Root.Query<Slider>().ToList())
                {
                    slider.value = slider.highValue;
                    yield return null;
                    slider.value = slider.lowValue;
                    yield return null;
                }
            }
            Assert.Greater(pressed, 150);
            yield return Seconds(1);
            Mods.Window.Toggle();
        }

        [UnityTest]
        public IEnumerator FollowsTheLanguageOfTheGame()
        {
            var before = Texts.Language;
            var titles = new HashSet<string>();
            Mods.Window.Toggle();
            Mods.Window.Show(Mods.Window.Pages.ElementAt(2));
            try
            {
                foreach (var language in new[] { "en", "pt", "es" })
                {
                    Texts.Select(language);
                    yield return null;
                    Assert.AreEqual(language, Texts.Language);
                    var root = Mods.GetComponent<UIDocument>().rootVisualElement;
                    var open = root.Q(className: "mod-page");
                    Assert.AreSame(Mods.Window.Pages.ElementAt(2).Root, open, "Another page is shown");
                    Assert.IsTrue(Mods.Window.IsOpen);
                    titles.Add(open.Q<Label>(className: "mod-title").text);
                    foreach (var page in Mods.Window.Pages.ToArray())
                    {
                        Mods.Window.Show(page);
                        yield return null;
                        foreach (var text in root.Query<TextElement>().ToList())
                            Assert.IsFalse(Regex.IsMatch(text.text, @"^[a-z]+\.[a-z]+$"), text.text + " has no text");
                    }
                    Mods.Window.Show(Mods.Window.Pages.ElementAt(2));
                }
            }
            finally { Texts.Select(before); }
            Assert.AreEqual(3, titles.Count, "The titles stay the same");
            Mods.Window.Toggle();
        }

        [UnityTest]
        public IEnumerator EveryTextIsTranslated()
        {
            var json = File.ReadAllText(ModTexts.FilePath);
            var table = new TextTable(json);
            CollectionAssert.AreEquivalent(Texts.Languages, table.Languages);
            var known = Regex.Matches(json, "\"key\": \"([^\"]+)\"").Select(match => match.Groups[1].Value).ToArray();
            CollectionAssert.AllItemsAreUnique(known);
            foreach (var key in known)
            {
                var texts = table.Languages.Select(language => table.Get(key, table.IndexOf(language))).ToArray();
                Assert.IsFalse(texts.Any(string.IsNullOrWhiteSpace), key);
                // Every language shows the same values.
                Assert.AreEqual(1, texts.Select(text => string.Join(" ", Regex.Matches(text, @"\{\d[^}]*\}").Select(match => match.Value))).Distinct().Count(), key);
            }
            var code = string.Join("\n", Directory.GetFiles(Path.GetDirectoryName(ModTexts.FilePath), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
            foreach (var key in known) StringAssert.Contains($"\"{key}\"", code, "Nothing uses " + key);
            var groups = string.Join("|", known.Select(key => key.Split('.')[0]).Distinct());
            foreach (Match match in Regex.Matches(code, $"\"((?:{groups})\\.[a-z]+)\""))
                CollectionAssert.Contains(known, match.Groups[1].Value);
            yield break;
        }

        [UnityTest]
        public IEnumerator EqualItemsShareASlot()
        {
            Mods.Weapons.Clear();
            var bandage = Items.Items.First(item => item.Key == "Bandage");
            for (var i = 0; i < 3; i++) Mods.Weapons.Give(bandage);
            yield return Seconds(.1f);
            var inventory = Player.Arms.Inventory;
            Assert.AreEqual(bandage, inventory.CurrentDefinition);
            Assert.AreEqual(1, Enumerable.Range(0, inventory.Count).Count(slot => !inventory[slot].IsEmpty));
        }

        [UnityTest]
        public IEnumerator KeysOpenTheMenuAndStopThePlayer()
        {
            Assert.IsTrue(GameInput.Enabled);
            yield return Tap(Key.F1);
            Assert.IsTrue(Mods.Window.IsOpen);
            Assert.IsFalse(GameInput.Enabled);
            yield return Tap(Key.F1);
            Assert.IsFalse(Mods.Window.IsOpen);
            Assert.IsTrue(GameInput.Enabled);
            yield return Tap(Key.F2);
            Assert.IsTrue(Settings.godMode);
        }

        [UnityTest]
        public IEnumerator EndlessLifeSurvivesAnything()
        {
            Settings.godMode = true;
            Player.TakeDamage(5000, true);
            yield return Seconds(1);
            Assert.AreEqual(LifeState.Alive, Player.Life);
            Assert.AreEqual(PlayerAvatar.Tuning.health, Player.Health);
            Assert.IsFalse(Player.IsBleeding);
            Settings.godMode = false;
            Player.TakeDamage(10, false);
            yield return null;
            Assert.Less(Player.Health, PlayerAvatar.Tuning.health);
        }

        [UnityTest]
        public IEnumerator FallsAndGetsUp()
        {
            Settings.keepPlaying = true;
            MatchMods.Begin();
            Mods.Player.FallDown();
            yield return Seconds(1);
            Assert.AreEqual(LifeState.Downed, Player.Life);
            Mods.Player.Revive();
            yield return Seconds(1);
            Assert.AreEqual(LifeState.Alive, Player.Life);
        }

        [UnityTest]
        public IEnumerator MatchGoesOnAfterDeath()
        {
            Settings.keepPlaying = true;
            MatchMods.Begin();
            var old = Player;
            Mods.Player.Die();
            yield return Until(() => Player != null && Player != old && Player.IsAlive, 25, "a new body");
            yield return Seconds(1);
            Assert.AreEqual(SessionState.Playing, GameSession.Instance.State);
            Mods.Player.Die();
            old = Player;
            yield return Until(() => Player != null && Player != old && Player.IsAlive, 25, "the second new body");
        }

        [UnityTest]
        public IEnumerator FlightEndsOnTheGround()
        {
            yield return Aim(0);
            var start = Player.transform.position;
            Settings.fly = true;
            Hold(Key.Space);
            yield return Seconds(1);
            Hold();
            yield return null;
            Assert.Greater(Player.transform.position.y, start.y + 5);
            var height = Player.transform.position.y;
            yield return Seconds(1);
            Assert.AreEqual(height, Player.transform.position.y, .01f, "It does not float");
            Settings.fly = false;
            yield return Seconds(.5f);
            Assert.AreEqual(start.y, Player.transform.position.y, .3f);
            Assert.AreEqual(PlayerAvatar.Tuning.health, Player.Health);
            Hold(Key.W);
            yield return Seconds(1);
            Hold();
            Assert.Greater(Vector3.Distance(start, Player.transform.position), 1, "Cannot walk after a flight");
        }

        [UnityTest]
        public IEnumerator GivesEveryItem()
        {
            foreach (var item in Items.Items)
            {
                Mods.Weapons.Give(item);
                yield return Seconds(.1f);
                Assert.AreEqual(item, Player.Arms.Inventory.CurrentDefinition);
                var shape = item.Model.GetComponentInChildren<MeshFilter>().sharedMesh;
                Assert.IsTrue(Player.Rig.HandRight.GetComponentsInChildren<MeshFilter>().Any(part => part.sharedMesh == shape), item.Key + " is not in the hand");
            }
            Mods.Weapons.Clear();
            yield return Seconds(.2f);
            Assert.IsTrue(Player.Arms.Inventory.Current.IsEmpty);
        }

        [UnityTest]
        public IEnumerator ShootsWithoutReloading()
        {
            Settings.endlessMagazine = true;
            var gun = Items.Items.OfType<FirearmDefinition>().First(item => item.Key == "AK47");
            Mods.Weapons.Give(gun);
            yield return Seconds(1);
            HoldMouse(true);
            yield return Seconds(gun.MagazineSize / gun.ShotsPerSecond * 1.5f);
            Assert.AreEqual(gun.MagazineSize, Player.Arms.Inventory.Current.loaded);
            Assert.IsTrue(Player.Arms.ShowsCrosshair, "The hands are busy with something else than shooting");
            HoldMouse();
        }

        [UnityTest]
        public IEnumerator NumbersChangeAndReturn()
        {
            var gun = Items.Items.OfType<FirearmDefinition>().First();
            var (damage, spread, walk) = (gun.Damage, gun.Spread, PlayerAvatar.Tuning.walkSpeed);
            Settings.damage = 3;
            Settings.noSpread = true;
            Settings.moveSpeed = 2;
            Settings.ApplyTuning();
            Settings.ApplyTuning();
            Assert.AreEqual(damage * 3, gun.Damage, .001f);
            Assert.AreEqual(0, gun.Spread);
            Assert.AreEqual(walk * 2, PlayerAvatar.Tuning.walkSpeed, .001f);
            Object.Destroy(Mods.gameObject);
            yield return null;
            Assert.AreEqual(damage, gun.Damage);
            Assert.AreEqual(spread, gun.Spread);
            Assert.AreEqual(walk, PlayerAvatar.Tuning.walkSpeed);
        }

        [UnityTest]
        public IEnumerator ZombiesAppearStopAndDie()
        {
            yield return Aim();
            Settings.godMode = true;
            Mods.Zombies.SpawnAround(5, 8);
            Assert.AreEqual(5, ZombieCount);
            yield return Seconds(.5f);
            Assert.IsTrue(ZombieDirector.Instance.Zombies.All(zombie => !zombie.IsRising), "They should already stand");
            Settings.freezeZombies = true;
            yield return Seconds(.2f);
            var places = Places();
            yield return Seconds(1.5f);
            CollectionAssert.AreEqual(places, Places());
            Settings.freezeZombies = false;
            yield return Seconds(2);
            CollectionAssert.AreNotEqual(places, Places(), "They stay still after being released");
            Mods.Zombies.KillAll();
            yield return Seconds(.5f);
            Assert.AreEqual(0, ZombieCount);
            Settings.freezeZombies = true;
            Mods.Zombies.SpawnNormally(3);
            yield return Until(() => ZombieDirector.Instance.Zombies.All(zombie => !zombie.IsRising), 10, "the reused zombies to rise");
            Mods.Zombies.RemoveAll();
            yield return Seconds(.2f);
            Assert.AreEqual(0, ZombieCount);
        }

        static List<Vector3> Places() => ZombieDirector.Instance.Zombies.Select(zombie => zombie.transform.position).ToList();

        [UnityTest]
        public IEnumerator EndlessZombiesOnlyCountDamage()
        {
            yield return Aim();
            Settings.immortalZombies = Settings.ignorePlayers = true;
            Settings.ApplyTuning();
            Mods.Zombies.SpawnAround(1, 6);
            yield return null;
            yield return null;
            var zombie = ZombieDirector.Instance.Zombies[0];
            for (var i = 0; i < 5; i++)
            {
                zombie.TakeDamage(new DamageInfo { amount = 500, head = true, attacker = Player.OwnerClientId });
                yield return null;
            }
            Assert.IsTrue(zombie.IsSpawned);
            yield return Seconds(2);
            Assert.IsNull(zombie.Target, "It still notices the player");
            Settings.immortalZombies = false;
            yield return null;
            Assert.Less(zombie.Health, 1000);
        }

        [UnityTest]
        public IEnumerator ChoosesTheWave()
        {
            Settings.pauseWaves = false;
            Settings.godMode = true;
            Settings.ApplyTuning();
            MatchMods.StartWave(12);
            yield return Seconds(3);
            Assert.AreEqual(12, MatchController.Instance.Wave);
            Assert.Greater(ZombieCount, 0);
            Settings.pauseWaves = true;
            Settings.ApplyTuning();
            // The zombies that the wave still owes come out in the meantime.
            for (var i = 0; i < 30; i++)
            {
                Mods.Zombies.RemoveAll();
                yield return Seconds(.5f);
            }
            Assert.AreEqual(12, MatchController.Instance.Wave);
        }

        [UnityTest]
        public IEnumerator StopsAndSetsTheTimeOfDay()
        {
            Mods.Match.TimeOfDay = .5f;
            Mods.Match.FreezeTime(true);
            yield return Seconds(2);
            Assert.AreEqual(.5f, Mods.Match.TimeOfDay, .002f);
            Mods.Match.TimeOfDay = .9f;
            Assert.AreEqual(.9f, Mods.Match.TimeOfDay, .002f);
            Mods.Match.FreezeTime(false);
            Assert.AreEqual(.9f, Mods.Match.TimeOfDay, .002f);
        }

        [UnityTest]
        public IEnumerator PlacesObjectsAndSupplies()
        {
            yield return Aim();
            var kinds = Items.Items.OfType<DeployableDefinition>().ToArray();
            foreach (var item in kinds) MatchMods.PlaceObject(item);
            yield return null;
            Assert.AreEqual(kinds.Length, Object.FindObjectsByType<Deployable>().Length);
            MatchMods.DropSupplies(true);
            yield return null;
            Assert.AreEqual(1, Object.FindObjectsByType<SupplyDrop>().Length);
            WeaponMods.DropAll();
            yield return Seconds(1);
            Assert.GreaterOrEqual(Object.FindObjectsByType<Collectable>().Length, Items.Items.Count);
            MatchMods.CleanUp();
            yield return Seconds(.2f);
            Assert.AreEqual(0, Object.FindObjectsByType<Deployable>().Length);
            Assert.AreEqual(0, Object.FindObjectsByType<Collectable>().Length);
        }

        [UnityTest]
        public IEnumerator FreeCameraReturnsThePlayer()
        {
            yield return Aim(0);
            var place = Player.transform.position;
            foreach (var mode in new[] { CameraMode.ThirdPerson, CameraMode.Front, CameraMode.Free })
            {
                Settings.camera = mode;
                Hold(mode == CameraMode.Free ? new[] { Key.W } : new Key[0]);
                yield return Seconds(1);
                Assert.Greater(Vector3.Distance(GameCamera.Current.transform.position, Player.Rig.EyePosition), 1, mode + " stays in the head");
            }
            Hold();
            Assert.Less(Vector3.Distance(place, Player.transform.position), .3f, "The body followed the camera");
            Settings.camera = CameraMode.FirstPerson;
            yield return Seconds(.3f);
            Assert.Less(Vector3.Distance(GameCamera.Current.transform.position, Player.Rig.EyePosition), .5f);
            Assert.IsTrue(Player.Motor.enabled && Player.Look.enabled && Player.Arms.enabled && Player.Interactor.enabled);
        }

        [UnityTest]
        public IEnumerator TimeStopsAndAdvancesOneFrame()
        {
            Mods.Pause(true);
            yield return null;
            var before = Time.time;
            yield return null;
            Assert.AreEqual(before, Time.time);
            Mods.StepFrame();
            yield return null;
            yield return null;
            yield return null;
            Assert.Greater(Time.time, before);
            Assert.Less(Time.time, before + .05f);
            Mods.SetTimeScale(.5f);
            yield return null;
            Assert.AreEqual(.5f, MatchController.Instance.Speed, "The others keep their speed");
            Mods.SetTimeScale(1);
            yield return null;
            Assert.AreEqual(1, Time.timeScale);
            Assert.AreEqual(1, MatchController.Instance.Speed);
        }

        [UnityTest]
        public IEnumerator StartsAnotherMatch()
        {
            var old = Player;
            Mods.StartCoroutine(MatchMods.Restart());
            var limit = Time.realtimeSinceStartup + 40;
            while ((Player == null || Player == old || !Player.IsAlive) && Time.realtimeSinceStartup < limit) yield return null;
            Assert.IsTrue(Player != null && Player != old && Player.IsAlive);
            Settings.godMode = true;
            Player.TakeDamage(5000, false);
            yield return Seconds(.5f);
            Assert.AreEqual(LifeState.Alive, Player.Life);
        }
    }
}
