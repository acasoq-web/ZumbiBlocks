using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine.UIElements;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>Pictures of all items with a search field and a filter by kind.</summary>
    class ItemGrid : VisualElement
    {
        static readonly (string text, ItemKind? kind)[] kinds =
        {
            ("items.all", null), ("items.firearms", ItemKind.Firearm), ("items.melee", ItemKind.Melee), ("items.throwables", ItemKind.Throwable),
            ("items.consumables", ItemKind.Consumable), ("items.deployables", ItemKind.Deployable)
        };

        readonly List<(ItemDefinition item, Button button)> entries = new();
        readonly List<Button> filters = new();
        readonly TextField search = new() { maxLength = 20 };
        ItemKind? kind;

        public ItemGrid(IReadOnlyList<ItemDefinition> items, Action<ItemDefinition> chosen)
        {
            var bar = new VisualElement();
            bar.AddToClassList("mod-row");
            bar.AddToClassList("mod-wrap");
            foreach (var (text, value) in kinds)
            {
                var button = ModPage.SmallButton(text, () => Filter(value));
                filters.Add(button);
                bar.Add(button);
            }
            Add(bar);

            var line = new VisualElement();
            line.AddToClassList("mod-row");
            var caption = new Label(ModTexts.Get("items.search"));
            caption.AddToClassList("mod-search");
            line.Add(caption);
            search.RegisterValueChangedCallback(_ => Show());
            line.Add(search);
            Add(line);

            var grid = new VisualElement();
            grid.AddToClassList("mod-grid");
            foreach (var item in items)
            {
                var button = new Button(() => chosen(item));
                button.AddToClassList("mod-item");
                var picture = new VisualElement { pickingMode = PickingMode.Ignore };
                picture.AddToClassList("mod-icon");
                picture.style.backgroundImage = item.Icon;
                button.Add(picture);
                button.Add(new Label(item.DisplayName) { pickingMode = PickingMode.Ignore });
                entries.Add((item, button));
                grid.Add(button);
            }
            Add(grid);
            Show();
        }

        void Filter(ItemKind? value)
        {
            kind = value;
            Show();
        }

        void Show()
        {
            for (var i = 0; i < filters.Count; i++) filters[i].EnableInClassList("mod-on", kinds[i].kind == kind);
            foreach (var (item, button) in entries)
            {
                var found = Contains(item.DisplayName) || Contains(item.Key);
                button.style.display = found && (kind == null || item.Kind == kind) ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        bool Contains(string name) => CultureInfo.InvariantCulture.CompareInfo.IndexOf(name, search.value.Trim(),
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }
}
