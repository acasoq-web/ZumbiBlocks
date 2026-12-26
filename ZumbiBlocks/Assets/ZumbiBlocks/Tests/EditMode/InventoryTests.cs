using NUnit.Framework;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Tests
{
    public class InventoryTests
    {
        static ItemCatalog Items => GameContent.Active.Items;

        Inventory inventory;

        [SetUp]
        public void CreateInventory()
        {
            inventory = new Inventory(Items);
            inventory.Load(new[] { "AK47", "PipeWrench", "Bandage", "", "", "", "", "", "", "" });
        }

        [Test]
        public void LoadIgnoresUnknownItems()
        {
            inventory.Load(new[] { "NotAnItem" });
            Assert.IsTrue(inventory[0].IsEmpty);
        }

        [Test]
        public void EqualItemsShareASlot()
        {
            var before = inventory[2].reserve;
            for (var i = 0; i < 3; i++) Assert.IsTrue(inventory.TryAdd(Items.Find("Bandage").CreateStack()));
            Assert.AreEqual(before + 3, inventory[2].reserve);
            Assert.IsTrue(inventory[3].IsEmpty);
        }

        [Test]
        public void HugeStacksStayAtTheLimit()
        {
            inventory.Set(2, new ItemStack(Items.Find("Bandage").Id, 1, short.MaxValue));
            Assert.IsTrue(inventory.TryAdd(Items.Find("Bandage").CreateStack()));
            Assert.AreEqual(short.MaxValue, inventory[2].reserve);
        }

        [Test]
        public void EqualItemsShareASlotWhenAllAreTaken()
        {
            for (var i = 3; i < inventory.Count; i++) inventory.Set(i, Items.Find("PipeWrench").CreateStack());
            var before = inventory[2].reserve;
            Assert.IsTrue(inventory.TryAdd(Items.Find("Bandage").CreateStack()));
            Assert.AreEqual(before + 1, inventory[2].reserve);
        }

        [Test]
        public void MeleeWeaponsUseTheirOwnSlot()
        {
            Assert.IsTrue(inventory.TryAdd(Items.Find("PipeWrench").CreateStack()));
            Assert.AreEqual(Items.Find("PipeWrench"), inventory.DefinitionAt(3));
        }

        [Test]
        public void FullInventoryRefusesNewItems()
        {
            for (var i = 0; i < inventory.Count; i++) inventory.Set(i, Items.Find("PipeWrench").CreateStack());
            Assert.IsFalse(inventory.TryAdd(Items.Find("Cleaver").CreateStack()));
        }

        [Test]
        public void ReloadMovesRoundsWithoutCreatingAny()
        {
            var weapon = (FirearmDefinition)Items.Find("AK47");
            inventory.Select(0);
            for (var i = 0; i < 12; i++) inventory.SpendRound();
            var total = inventory.Current.loaded + inventory.Current.reserve;
            inventory.Reload(weapon);
            Assert.AreEqual(weapon.MagazineSize, inventory.Current.loaded);
            Assert.AreEqual(total, inventory.Current.loaded + inventory.Current.reserve);
        }

        [Test]
        public void MovedItemsStayInTheHand()
        {
            inventory.Select(0);
            inventory.Move(0, 2);
            Assert.AreEqual(Items.Find("AK47"), inventory.DefinitionAt(2));
            Assert.AreEqual(Items.Find("Bandage"), inventory.DefinitionAt(0));
            Assert.AreEqual(2, inventory.Selected);
            inventory.Move(0, 2);
            Assert.AreEqual(Items.Find("AK47"), inventory.CurrentDefinition);
            Assert.AreEqual(0, inventory.Selected);
        }

        [Test]
        public void OneUnitLeavesTheStack()
        {
            var units = inventory[2].reserve;
            inventory.TryAdd(Items.Find("Bandage").CreateStack());
            Assert.AreEqual(1, inventory.Take(2, true).reserve);
            Assert.AreEqual(units, inventory[2].reserve);
            inventory.Take(2, false);
            Assert.IsTrue(inventory[2].IsEmpty);
        }

        [Test]
        public void TheLastUnitLeavesAnEmptySlot()
        {
            inventory.Select(2);
            while (!inventory.ConsumeOne()) { }
            Assert.IsTrue(inventory.Current.IsEmpty);
        }
    }
}
