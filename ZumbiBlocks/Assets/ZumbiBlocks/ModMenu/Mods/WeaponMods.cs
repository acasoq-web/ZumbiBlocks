using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>Gives items to the local player and keeps their ammunition full.</summary>
    class WeaponMods
    {
        const short PlentyRounds = 999, PlentyItems = 99;

        readonly ModSettings settings;
        Inventory inventory;

        public WeaponMods(ModSettings settings) => this.settings = settings;

        public void Update()
        {
            var current = PlayerMods.Alive != null ? PlayerMods.Alive.Arms.Inventory : null;
            if (ReferenceEquals(current, inventory)) return;
            if (inventory != null) inventory.Changed -= Refill;
            inventory = current;
            if (inventory == null) return;
            inventory.Changed += Refill;
            Refill();
        }

        /// <summary>Tops up the slots. It runs with every change, so the game never sees an empty magazine.</summary>
        public void Refill()
        {
            if (inventory == null) return;
            for (var slot = 0; slot < inventory.Count; slot++)
            {
                var stack = inventory[slot];
                var full = stack;
                switch (inventory.DefinitionAt(slot))
                {
                    case FirearmDefinition gun:
                        if (settings.endlessMagazine) full.loaded = (short)gun.MagazineSize;
                        if (settings.endlessReserve) full.reserve = PlentyRounds;
                        break;
                    case { Stackable: true } when settings.endlessItems:
                        full.reserve = PlentyItems;
                        break;
                }
                if (full.Equals(stack)) continue;
                // Writing a slot raises the event again, which takes care of the remaining slots.
                inventory.Set(slot, full);
                return;
            }
        }

        public void FillOnce()
        {
            if (inventory == null) return;
            for (var slot = 0; slot < inventory.Count; slot++)
                if (inventory.DefinitionAt(slot) is FirearmDefinition gun)
                    inventory.Set(slot, new ItemStack(gun.Id, gun.MagazineSize, gun.MagazineSize * 5));
            if (PlayerMods.Alive != null) PlayerMods.Alive.Held.SetMagazineVisible(true);
        }

        /// <summary>Puts an item in the hand. It replaces the held item only when there is no room for it.</summary>
        public void Give(ItemDefinition item)
        {
            if (inventory == null) return;
            var arms = PlayerMods.Alive.Arms;
            arms.Interrupt();
            if (!inventory.HasRoomFor(item.Id)) inventory.Take(inventory.Selected);
            var slot = inventory.SlotFor(item.Id);
            inventory.TryAdd(Fresh(item));
            inventory.Select(slot);
            arms.WantedSlot = slot;
            arms.RefreshHeldItem();
            arms.Ready();
        }

        static ItemStack Fresh(ItemDefinition item)
        {
            var stack = item.CreateStack();
            if (item is FirearmDefinition gun) stack.reserve = (short)(gun.MagazineSize * 5);
            else if (item.Stackable) stack.reserve = 5;
            return stack;
        }

        public void Clear()
        {
            if (inventory == null) return;
            var arms = PlayerMods.Alive.Arms;
            arms.Interrupt();
            inventory.TakeAll();
            arms.RefreshHeldItem();
            arms.Ready();
        }

        /// <summary>Drops an item in front of the player.</summary>
        public static void Drop(ItemDefinition item)
        {
            if (PlayerMods.IsHost && PlayerMods.Alive != null) Place(item, new Vector3(0, 1, 1.6f));
        }

        /// <summary>Lays every item of the game on the ground, in rows.</summary>
        public static void DropAll()
        {
            if (!PlayerMods.IsHost || PlayerMods.Alive == null) return;
            var items = GameContent.Active.Items.Items;
            for (var i = 0; i < items.Count; i++) Place(items[i], new Vector3((i % 8 - 3.5f) * 1.1f, 1, 2 + i / 8 * 1.1f));
        }

        static void Place(ItemDefinition item, Vector3 offset)
        {
            var body = PlayerMods.Alive.transform;
            LootDirector.Instance.SpawnItem(Fresh(item), body.TransformPoint(offset), body.eulerAngles.y + 90, 0);
        }

        /// <summary>Numbers of the held weapon, with the changes of the menu.</summary>
        public string Describe() => inventory?.CurrentDefinition switch
        {
            null => ModTexts.Get("weapon.none"),
            FirearmDefinition gun => ModTexts.Get("weapon.firearm", gun.DisplayName, ShotDamage(gun), gun.ShotsPerSecond, gun.MagazineSize,
                gun.Spread, gun.HipSpread, gun.VerticalRecoil, gun.AimZoom),
            MeleeDefinition melee => ModTexts.Get("weapon.melee", melee.DisplayName, melee.Damage, melee.DamageVariation, melee.Range),
            var item => ModTexts.Get("weapon.units", item.DisplayName, inventory.Current.reserve)
        };

        static string ShotDamage(FirearmDefinition gun)
        {
            var damage = gun.Damage.ToString("0.#", ModTexts.Culture);
            return gun.Pellets > 1 ? $"{damage} x{gun.Pellets}" : damage;
        }
    }
}
