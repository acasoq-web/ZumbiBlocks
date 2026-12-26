using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>The ten slots, the name of the item in the hand and its ammunition.</summary>
    class WeaponPanel : HudPanel
    {
        readonly Slot[] slots = new Slot[PlayerProfile.SlotCount];
        readonly Label name, loaded, reserve;
        readonly VisualElement throwBar;
        Inventory inventory;

        public WeaponPanel(VisualElement root)
        {
            var parent = root.Q("slots");
            for (var i = 0; i < slots.Length; i++) parent.Add(slots[i] = new Slot { pickingMode = PickingMode.Ignore });
            name = root.Q<Label>("weapon-name");
            loaded = root.Q<Label>("weapon-loaded");
            reserve = root.Q<Label>("weapon-reserve");
            throwBar = root.Q("throw-bar");
        }

        public override void Attach(PlayerAvatar player)
        {
            inventory = player.Arms.Inventory;
            inventory.Changed += Refresh;
            Refresh();
        }

        public override void Detach(PlayerAvatar player)
        {
            if (inventory != null) inventory.Changed -= Refresh;
            inventory = null;
        }

        void Refresh()
        {
            for (var i = 0; i < slots.Length; i++) slots[i].Show(inventory.DefinitionAt(i));
            var item = inventory.CurrentDefinition;
            var stack = inventory.Current;
            name.text = item != null ? item.DisplayName : "";
            loaded.text = item is FirearmDefinition ? stack.loaded.ToString() : "";
            reserve.text = item switch
            {
                null or MeleeDefinition => "",
                FirearmDefinition => "/ " + stack.reserve,
                _ => "x" + stack.reserve
            };
        }

        public override void Update(PlayerAvatar player)
        {
            if (player == null) return;
            for (var i = 0; i < slots.Length; i++) slots[i].Selected = i == player.Arms.WantedSlot;
            throwBar.style.width = 90 * player.Arms.ThrowCharge;
        }
    }
}
