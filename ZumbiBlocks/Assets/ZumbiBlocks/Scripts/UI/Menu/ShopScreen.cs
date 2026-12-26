using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.UI
{
    /// <summary>Buys and sells the items carried into a match.</summary>
    class ShopScreen : MenuScreen
    {
        readonly Dictionary<ItemDefinition, VisualElement> rows = new();
        SlotGrid grid;
        Button buy, sell;
        Label note;
        ItemDefinition wanted;
        int slot = -1;

        public override void Build(VisualElement content)
        {
            var page = new VisualElement().With("shop").AddTo(content);
            var table = new VisualElement().With("table").AddTo(page);
            var header = new VisualElement().With("table-header").AddTo(table);
            header.Add(UiKit.Text(Texts.Get("character.shop"), "cell", "cell-icon"));
            header.Add(UiKit.Text(Texts.Get("shop.name"), "cell", "cell-name"));
            header.Add(UiKit.Text(Texts.Get("shop.price"), "cell", "cell-price"));
            var list = new ScrollView { verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible, mouseWheelScrollSize = 120 }.AddTo(table);
            list.style.flexGrow = 1;
            rows.Clear();
            foreach (var item in GameContent.Active.Items.Shop.OrderBy(item => item.Kind).ThenBy(item => item.Price)) list.Add(rows[item] = Row(item));

            var bottom = new VisualElement().With("shop-bottom").AddTo(page);
            var equipment = new VisualElement().With("shop-equipment").AddTo(bottom);
            equipment.Add(UiKit.Text(Texts.Get("hud.inventory"), "slots-title"));
            grid = new SlotGrid(EquipmentScreen.ItemAt, null, EquipmentScreen.IsUnknown).AddTo(equipment);
            grid.Clicked += PickSlot;
            grid.Moved += (from, to) =>
            {
                EquipmentScreen.Swap(from, to);
                PickSlot(to);
            };
            var actions = new VisualElement().With("shop-actions").AddTo(bottom);
            actions.Add(note = UiKit.Text("", "note", "error"));
            actions.Add(buy = UiKit.SmallButton("shop.buy", Buy));
            actions.Add(sell = UiKit.SmallButton("shop.sell", Sell));
            actions.Add(UiKit.SmallButton("menu.back", Menu.Back));

            // The shop may sell other items than the last time.
            if (slot >= 0) PickSlot(slot);
            else PickItem(wanted != null && rows.ContainsKey(wanted) ? wanted : rows.Keys.FirstOrDefault());
        }

        VisualElement Row(ItemDefinition item)
        {
            var row = new VisualElement().With("row");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore }.With("cell", "cell-icon").AddTo(row);
            var picture = new VisualElement { pickingMode = PickingMode.Ignore }.With("slot-icon").AddTo(icon);
            picture.style.backgroundImage = item.Icon;
            row.Add(UiKit.Text(item.DisplayName, "cell", "cell-name"));
            row.Add(UiKit.Text(item.Price + " $", "cell", "cell-price"));
            row.RegisterCallback<PointerDownEvent>(_ => PickItem(item));
            return row;
        }

        void PickItem(ItemDefinition item)
        {
            (wanted, slot) = (item, -1);
            Refresh();
        }

        void PickSlot(int index)
        {
            if (string.IsNullOrEmpty(Profile.loadout[index])) return;
            (wanted, slot) = (null, index);
            Refresh();
        }

        void Refresh()
        {
            foreach (var (item, row) in rows) row.EnableInClassList("row--selected", item == wanted);
            grid.Refresh();
            grid.Select(slot);
            var hasRoom = Profile.loadout.Any(string.IsNullOrEmpty);
            buy.SetEnabled(wanted != null && Profile.money >= wanted.Price && hasRoom);
            sell.SetEnabled(slot >= 0);
            var unknown = slot >= 0 && EquipmentScreen.IsUnknown(slot);
            note.text = unknown ? Texts.Get("shop.unknown") : wanted != null && !hasRoom ? Texts.Get("shop.full") : "";
            var shown = slot >= 0 ? EquipmentScreen.ItemAt(slot) : wanted;
            if (shown == null)
            {
                Menu.Side.Reset();
                Menu.Stage.ShowCharacter();
                return;
            }
            Menu.Side.RefreshMoney();
            Menu.Side.ShowItem(shown, wanted != null ? -shown.Price : shown.SellPrice);
            Menu.Stage.ShowItem(shown);
        }

        void Buy()
        {
            var free = Array.FindIndex(Profile.loadout, string.IsNullOrEmpty);
            if (wanted == null || free < 0 || Profile.money < wanted.Price) return;
            Profile.money -= wanted.Price;
            Profile.loadout[free] = wanted.Key;
            ProfileStore.Save();
            Refresh();
        }

        void Sell()
        {
            if (slot < 0) return;
            if (EquipmentScreen.ItemAt(slot) is { } item) Profile.money += item.SellPrice;
            Profile.loadout[slot] = "";
            ProfileStore.Save();
            slot = -1;
            Refresh();
        }
    }
}
