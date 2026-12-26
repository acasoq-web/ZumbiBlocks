using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Tests
{
    public class ItemTests : MatchTest
    {
        IEnumerator LookAtGround(params string[] items)
        {
            Give(items);
            Place(OpenPlace(), 0, -45);
            yield return Seconds(.5f);
        }

        static Vector3 InFront => Player.transform.position + new Vector3(0, .4f, 1.8f);

        IEnumerator Use()
        {
            yield return Seconds(1);
            Assert.IsNotNull(Player.Interactor.Target, "Nothing to use");
            yield return Tap(Key.E);
            yield return Seconds(1);
        }

        [UnityTest]
        public IEnumerator TakesItemsFromTheGround()
        {
            yield return LookAtGround("AK47");
            LootDirector.Instance.SpawnItem(Items.Find("Bandage").CreateStack(), InFront, 0, 0);
            yield return Use();
            Assert.AreEqual(Items.Find("Bandage"), Player.Arms.Inventory.DefinitionAt(1));
            Assert.IsEmpty(GroundLabels.All);
        }

        [UnityTest]
        public IEnumerator TakenItemsJoinTheOnesInTheBag()
        {
            yield return LookAtGround("AK47", "Bandage");
            var before = Player.Arms.Inventory[1].reserve;
            LootDirector.Instance.SpawnItem(Items.Find("Bandage").CreateStack(), InFront, 0, 0);
            yield return Use();
            Assert.AreEqual(before + 1, Player.Arms.Inventory[1].reserve);
            Assert.IsTrue(Player.Arms.Inventory[2].IsEmpty);
            Assert.IsEmpty(GroundLabels.All);
        }

        [UnityTest]
        public IEnumerator CratesFillTheWeapon()
        {
            yield return LookAtGround("AK47");
            var before = Player.Arms.Inventory[0].reserve;
            LootDirector.Instance.SpawnCrate(InFront);
            yield return Use();
            Assert.Greater(Player.Arms.Inventory[0].reserve, before);
        }

        [UnityTest]
        public IEnumerator DroppedItemsLieOnTheGround()
        {
            yield return LookAtGround("AK47");
            yield return Tap(Key.G);
            yield return Seconds(1);
            Assert.IsTrue(Player.Arms.Inventory[0].IsEmpty);
            Assert.AreEqual(GameContent.Active.Items.Find("AK47").DisplayName, GroundLabels.All.Single().Label);
        }

        [UnityTest]
        public IEnumerator OneItemOfAStackIsDropped()
        {
            yield return LookAtGround("Bandage", "AK47");
            var inventory = Player.Arms.Inventory;
            inventory.Set(0, new ItemStack(Items.Find("Bandage").Id, 0, 3));
            Hold(Key.LeftAlt);
            yield return null;
            Hold(Key.LeftAlt, Key.G);
            yield return Seconds(.1f);
            Hold();
            yield return Seconds(1);
            Assert.AreEqual(2, inventory[0].reserve);
            Assert.AreEqual(1, GroundLabels.All.Count());

            // The same key counts when an item is pulled out of the window.
            yield return Tap(Key.I);
            yield return Seconds(.3f);
            var outside = new Vector2(2, 2);
            Assert.IsFalse(Screen.Q("inventory-window").worldBound.Contains(outside));
            Hold(Key.LeftAlt);
            yield return null;
            yield return null;
            yield return Drag(SlotAt(0), outside);
            Hold();
            yield return Seconds(.1f);
            Assert.AreEqual(1, inventory[0].reserve);
            yield return Drag(SlotAt(0), outside);
            Assert.IsTrue(inventory[0].IsEmpty);
            yield return Seconds(1);
            Assert.AreEqual(3, GroundLabels.All.Count());
        }

        static VisualElement SlotAt(int index) => Screen.Q("inventory-window").Query(className: "slot").ToList()[index];

        [UnityTest]
        public IEnumerator WeaponsChangePlacesInTheWindow()
        {
            Give("AK47", "Glock", "", "Bandage");
            yield return Seconds(.3f);
            var inventory = Player.Arms.Inventory;
            yield return Tap(Key.I);
            yield return Seconds(.3f);
            yield return Drag(SlotAt(0), SlotAt(1).worldBound.center);
            yield return Seconds(1);
            Assert.AreEqual(Items.Find("Glock"), inventory.DefinitionAt(0));
            Assert.AreEqual(Items.Find("AK47"), inventory.DefinitionAt(1));
            Assert.AreEqual(Items.Find("AK47"), inventory.CurrentDefinition, "The hand changed its weapon");
            Assert.IsTrue(SlotAt(1).ClassListContains("slot--selected"));
            yield return Drag(SlotAt(3), SlotAt(1).worldBound.center);
            yield return Seconds(1);
            Assert.AreEqual(Items.Find("AK47"), inventory.DefinitionAt(3));
            Assert.AreEqual(3, inventory.Selected);
            yield return Tap(Key.I);
            yield return Tap(Key.Digit1);
            yield return Until(() => inventory.CurrentDefinition == Items.Find("Glock"), 3, "the other weapon");
        }

        [UnityTest]
        public IEnumerator TheFlashlightShinesWhileItIsHeld()
        {
            Give("Flashlight", "AK47");
            yield return Seconds(.5f);
            var lamp = Player.GetComponentsInChildren<Light>().Single(light => light.type == LightType.Spot);
            Assert.IsTrue(lamp.isActiveAndEnabled);
            Assert.Greater(Vector3.Dot(lamp.transform.forward, Player.transform.forward), .8f, "It does not point ahead");
            yield return Tap(Key.Digit2);
            yield return Until(() => Player.Arms.Inventory.Selected == 1, 3, "the other weapon");
            yield return Seconds(.5f);
            Assert.IsFalse(Player.GetComponentsInChildren<Light>().Any(light => light.type == LightType.Spot));
        }

        [UnityTest]
        public IEnumerator TheRadioBringsSupplies()
        {
            yield return LookAtGround("MilitaryRadio");
            yield return Click();
            SupplyDrop drop = null;
            yield return Until(() => (drop = Object.FindAnyObjectByType<SupplyDrop>()) != null, 60, "the supplies");
            Assert.IsTrue(drop.parachute.activeSelf);
            Assert.IsTrue(drop.signal.gameObject.activeSelf);
            yield return Until(() => !drop.parachute.activeSelf, 40, "the landing");
            Assert.IsFalse(drop.signal.gameObject.activeSelf);
            Assert.Less(drop.transform.position.y, 15);
            drop.Interact(Player);
            yield return null;
            yield return null;
            Assert.IsTrue(drop == null);
            Assert.AreEqual(GameContent.Active.Match.supplyItems, GroundLabels.All.Count);
        }

        [UnityTest]
        public IEnumerator MedicineHeals()
        {
            yield return LookAtGround("MedShot");
            Player.TakeDamage(60, true);
            yield return null;
            var hurt = Player.Health;
            yield return Click();
            yield return Until(() => Player.Health > hurt + 5, 8, "the medicine to work");
            Assert.IsTrue(Player.Arms.Inventory[0].IsEmpty);
        }

        [UnityTest]
        public IEnumerator BandagesStopBleeding()
        {
            yield return LookAtGround("Bandage");
            Player.TakeDamage(5, true);
            yield return null;
            Assert.IsTrue(Player.IsBleeding);
            yield return Click();
            yield return Until(() => !Player.IsBleeding, 8, "the bandage to work");
        }

        [UnityTest]
        public IEnumerator LightsAreWornOnTheBelt()
        {
            yield return LookAtGround(Items.Items.OfType<ThrowableDefinition>().First(item => item.EmitsLight).Key);
            HoldMouse(middle: true);
            yield return Seconds(.2f);
            HoldMouse();
            yield return Seconds(1);
            Assert.IsTrue(Player.HasBeltLight);
            Assert.IsTrue(Player.Rig.Belt.GetComponentsInChildren<Light>().Length > 0);
        }

        [UnityTest]
        public IEnumerator ThrownLightsComeToRest()
        {
            yield return LookAtGround("AK47");
            var forward = Player.transform.forward;
            foreach (var light in Items.Items.OfType<ThrowableDefinition>().Where(item => item.EmitsLight))
                ThrownItem.Spawn(light, Player.transform.position + forward + Vector3.up * 1.4f, Quaternion.identity, forward * 8 + Vector3.up * 2, 0);
            yield return Seconds(4);
            var thrown = Object.FindObjectsByType<ThrownItem>(FindObjectsInactive.Exclude);
            Assert.IsNotEmpty(thrown);
            foreach (var item in thrown) Assert.Less(item.GetComponent<Rigidbody>().angularVelocity.magnitude, .5f, item.name);
        }

        [UnityTest]
        public IEnumerator GrenadesExplodeAfterTheFuse()
        {
            yield return LookAtGround("FragGrenade");
            Place(Player.transform.position, 0, 20);
            HoldMouse(true);
            yield return Seconds(1.2f);
            HoldMouse();
            yield return Until(() => Object.FindAnyObjectByType<ThrownItem>() != null, 2, "the throw");
            yield return Until(() => Object.FindAnyObjectByType<ThrownItem>() == null, 10, "the explosion");
        }
    }
}
