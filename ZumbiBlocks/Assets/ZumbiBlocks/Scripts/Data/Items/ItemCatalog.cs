using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>
    /// Every item of the game. The position in the list is the identifier sent over the network, which is the same for
    /// everyone in a match because all of them use the same mods.
    /// </summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Item Catalog")]
    public class ItemCatalog : ScriptableObject
    {
        [SerializeField] ItemDefinition[] items = Array.Empty<ItemDefinition>();
        [Tooltip("Items sold by the weapon store.")]
        [SerializeField] ItemDefinition[] shop = Array.Empty<ItemDefinition>();

        readonly Dictionary<string, ItemDefinition> byKey = new();

        public IReadOnlyList<ItemDefinition> Items => items;
        public IReadOnlyList<ItemDefinition> Shop => shop;

        void OnEnable() => Refresh();

        /// <summary>Replaces the lists.</summary>
        public void Set(IEnumerable<ItemDefinition> all, IEnumerable<ItemDefinition> sold)
        {
            (items, shop) = (all.ToArray(), sold.ToArray());
            Refresh();
        }

        public void Add(ItemDefinition item) => Set(items.Append(item), shop);

        /// <summary>Puts an item in the shop or takes it out.</summary>
        public void SetForSale(ItemDefinition item, bool sold) => shop = (sold ? shop.Where(other => other != item).Append(item) : shop.Where(other => other != item)).ToArray();

        /// <summary>Numbers the items after the list was changed.</summary>
        void Refresh()
        {
            byKey.Clear();
            for (var i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                items[i].Id = (ushort)i;
                byKey[items[i].Key ?? items[i].name] = items[i];
            }
        }

        /// <summary>Returns the item with the given identifier, or null when the identifier is not valid.</summary>
        public ItemDefinition Get(ushort id) => id < items.Length ? items[id] : null;

        public ItemDefinition Find(string key) => !string.IsNullOrEmpty(key) && byKey.TryGetValue(key, out var item) ? item : null;
    }
}
