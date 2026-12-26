using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>
    /// Window where items change slots. An item released outside the window is dropped, or one unit of it while the key for
    /// that is held.
    /// </summary>
    class InventoryWindow : HudPanel
    {
        static readonly string[] equipmentIcons = { "Helmet", "Chest", "Backpack" };

        readonly VisualElement screen, window;
        SlotGrid grid;
        PlayerAvatar owner;
        int closedFrame = -1;

        public bool TakesPauseKey => grid != null || closedFrame == Time.frameCount;

        public InventoryWindow(VisualElement root)
        {
            screen = root.Q("inventory");
            window = root.Q("inventory-window");
        }

        public override void Detach(PlayerAvatar player) => Close();
        public override void Dispose() => GameInput.Unblock(this);

        public override void Update(PlayerAvatar player)
        {
            var usable = player != null && player.IsAlive;
            if (grid != null && (!usable || GameInput.InventoryPressed || GameInput.PausePressed)) Close();
            else if (grid == null && usable && GameInput.InventoryPressed && GameInput.Enabled) Open(player);
        }

        void Open(PlayerAvatar player)
        {
            owner = player;
            GameInput.Block(this);
            screen.SetVisible(true);
            window.Clear();
            window.Add(UiKit.Text(Texts.Get("hud.inventory"), "inventory-title"));
            new VisualElement().With("inventory-divider").AddTo(window);
            var equipment = new VisualElement().With("equipment").AddTo(window);
            foreach (var icon in equipmentIcons)
            {
                var row = new VisualElement().With("equipment-row").AddTo(equipment);
                var frame = new VisualElement().With("equipment-icon").AddTo(row);
                new VisualElement().With("picture").AddTo(frame).style.backgroundImage = UiIcons.Load(icon);
                new VisualElement().With("equipment-slot").AddTo(row);
                new VisualElement().With("equipment-state").AddTo(row);
            }

            var inventory = player.Arms.Inventory;
            grid = new SlotGrid(inventory.DefinitionAt, AmountAt).AddTo(window);
            grid.Select(inventory.Selected);
            grid.Moved += owner.Arms.MoveSlot;
            grid.Dropped += (slot, position) =>
            {
                if (!window.worldBound.Contains(position)) owner.Arms.DropSlot(slot, GameInput.DropOne);
            };
            inventory.Changed += OnChanged;
        }

        void OnChanged()
        {
            grid.Refresh();
            grid.Select(owner.Arms.Inventory.Selected);
        }

        int AmountAt(int slot)
        {
            var inventory = owner.Arms.Inventory;
            return inventory.DefinitionAt(slot) is null or FirearmDefinition or MeleeDefinition ? 0 : inventory[slot].reserve;
        }

        void Close()
        {
            if (grid == null) return;
            owner.Arms.Inventory.Changed -= OnChanged;
            grid = null;
            closedFrame = Time.frameCount;
            window.Clear();
            screen.SetVisible(false);
            GameInput.Unblock(this);
        }
    }
}
