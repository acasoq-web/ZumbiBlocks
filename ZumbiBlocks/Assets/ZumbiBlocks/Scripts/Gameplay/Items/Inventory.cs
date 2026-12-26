using System;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Items carried by a player. Holds only data, so it works without a scene.</summary>
    public class Inventory
    {
        readonly ItemCatalog catalog;
        readonly ItemStack[] slots = new ItemStack[PlayerProfile.SlotCount];

        public event Action Changed;

        public int Selected { get; private set; }
        public int Count => slots.Length;
        public ItemStack this[int slot] => slots[slot];
        public ItemStack Current => slots[Selected];

        public Inventory(ItemCatalog catalog)
        {
            this.catalog = catalog;
            Array.Fill(slots, ItemStack.Empty);
        }

        public ItemDefinition DefinitionAt(int slot) => slots[slot].IsEmpty ? null : catalog.Get(slots[slot].item);
        public ItemDefinition CurrentDefinition => DefinitionAt(Selected);

        /// <summary>Replaces the content with fresh copies of the named items.</summary>
        public void Load(string[] keys)
        {
            for (var i = 0; i < slots.Length; i++)
            {
                var item = i < keys.Length ? catalog.Find(keys[i]) : null;
                slots[i] = item != null ? item.CreateStack() : ItemStack.Empty;
            }
            Changed?.Invoke();
        }

        public void Select(int slot)
        {
            if (slot == Selected) return;
            Selected = slot;
            Changed?.Invoke();
        }

        public void Set(int slot, ItemStack stack)
        {
            slots[slot] = stack;
            Changed?.Invoke();
        }

        int FreeSlot() => Array.FindIndex(slots, slot => slot.IsEmpty);

        int MatchingStack(ushort item) => catalog.Get(item) is { Stackable: true }
            ? Array.FindIndex(slots, slot => slot.item == item)
            : -1;

        /// <summary>Slot that receives an item: the stack of the same item, else the first free one, or -1.</summary>
        public int SlotFor(ushort item)
        {
            var slot = MatchingStack(item);
            return slot >= 0 ? slot : FreeSlot();
        }

        public bool HasRoomFor(ushort item) => SlotFor(item) >= 0;

        /// <summary>Joins an item to the stack the player already has, or puts it in a free slot.</summary>
        public bool TryAdd(ItemStack stack)
        {
            var slot = SlotFor(stack.item);
            if (slot < 0) return false;
            if (slots[slot].IsEmpty) slots[slot] = stack;
            else AddReserve(slot, stack.reserve);
            Changed?.Invoke();
            return true;
        }

        void AddReserve(int slot, int amount) => slots[slot].reserve = (short)Math.Min(short.MaxValue, slots[slot].reserve + amount);

        /// <summary>Uses one unit of the selected stack. Returns true when nothing is left.</summary>
        public bool ConsumeOne()
        {
            slots[Selected].reserve--;
            var empty = slots[Selected].reserve <= 0;
            if (empty) slots[Selected] = ItemStack.Empty;
            Changed?.Invoke();
            return empty;
        }

        /// <summary>Removes the content of a slot, or one unit of a stack, and returns it.</summary>
        public ItemStack Take(int slot, bool single = false)
        {
            var stack = slots[slot];
            if (single && stack.reserve > 1 && DefinitionAt(slot) is { Stackable: true })
            {
                slots[slot].reserve--;
                stack.reserve = 1;
            }
            else slots[slot] = ItemStack.Empty;
            Changed?.Invoke();
            return stack;
        }

        /// <summary>
        /// Swaps two slots, or joins them when both hold the same stackable item. The selection goes along with its item, so
        /// the hand keeps what it holds.
        /// </summary>
        /// <returns>A function that tells where the content of a slot is now.</returns>
        public Func<int, int> Move(int from, int to)
        {
            if (from == to || slots[from].IsEmpty) return slot => slot;
            var joined = slots[from].item == slots[to].item && DefinitionAt(to).Stackable;
            if (joined)
            {
                AddReserve(to, slots[from].reserve);
                slots[from] = ItemStack.Empty;
            }
            else (slots[from], slots[to]) = (slots[to], slots[from]);
            int Follow(int slot) => slot == from ? to : slot == to && !joined ? from : slot;
            Selected = Follow(Selected);
            Changed?.Invoke();
            return Follow;
        }

        public void SpendRound()
        {
            slots[Selected].loaded--;
            Changed?.Invoke();
        }

        public bool CanReload(FirearmDefinition firearm) => Current.loaded < firearm.MagazineSize && Current.reserve > 0;

        /// <summary>Moves rounds from the reserve to the magazine. Rounds that do not fit go back to the reserve.</summary>
        public void Reload(FirearmDefinition firearm)
        {
            var stack = slots[Selected];
            int moved = Math.Min(firearm.ReloadRounds, stack.reserve);
            moved = Math.Min(moved, firearm.MagazineSize - stack.loaded);
            stack.loaded += (short)moved;
            stack.reserve -= (short)moved;
            slots[Selected] = stack;
            Changed?.Invoke();
        }

        /// <summary>Slot of the firearm that receives rounds from an ammo crate, or -1.</summary>
        public int AmmoSlot()
        {
            if (CurrentDefinition is FirearmDefinition) return Selected;
            for (var i = 0; i < slots.Length; i++)
                if (DefinitionAt(i) is FirearmDefinition) return i;
            return -1;
        }

        public void AddRounds(int slot, int rounds)
        {
            AddReserve(slot, rounds);
            Changed?.Invoke();
        }

        /// <summary>Empties the inventory and returns what it contained.</summary>
        public ItemStack[] TakeAll()
        {
            var taken = Array.FindAll(slots, slot => !slot.IsEmpty);
            Array.Fill(slots, ItemStack.Empty);
            Changed?.Invoke();
            return taken;
        }
    }
}
