using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>List of items with a chance proportional to their weight.</summary>
    [Serializable]
    public class LootTable
    {
        [Serializable]
        public struct Entry
        {
            public ItemDefinition item;
            public int weight;
        }

        public List<Entry> entries = new();
        [Tooltip("Weight of an ammo crate in this table.")]
        public int ammoCrateWeight;

        /// <summary>Picks an entry using a value from 0 (inclusive) to 1 (exclusive). Null means an ammo crate.</summary>
        public ItemDefinition Pick(float random)
        {
            var total = ammoCrateWeight;
            foreach (var entry in entries) total += entry.weight;
            var target = random * total - ammoCrateWeight;
            if (target < 0) return null;
            foreach (var entry in entries)
            {
                target -= entry.weight;
                if (target < 0) return entry.item;
            }
            return entries.Count > 0 ? entries[^1].item : null;
        }

        /// <summary>Changes the weight of an item. Zero takes it out of the table.</summary>
        public void SetWeight(ItemDefinition item, int weight)
        {
            entries.RemoveAll(entry => entry.item == item);
            if (weight > 0) entries.Add(new Entry { item = item, weight = weight });
        }
    }

    /// <summary>Waves, rewards and item spawning of a match.</summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Match Rules")]
    public class MatchRules : ScriptableObject
    {
        [Header("Waves")]
        [Range(1, 10000)] public int firstWaveZombies = 15;
        [Range(0, 1000)] public int zombiesPerWave = 1;
        [Range(1, 64)] public int zombieLimit = 50;
        [Tooltip("The next wave starts when this many zombies or fewer are left.")]
        [Range(0, 64)] public int zombiesLeftForNextWave = 3;
        [Range(5, 36000)] public float longestWave = 120;

        [Header("Rewards")]
        [Range(0, 100000)] public float killReward = 7;
        [Range(0, 3)] public float killRewardGrowth = 1.11f;
        public int reviveReward = 50;

        [Header("Items on the map")]
        [Range(0, 200)] public int itemLimit = 20;
        [Range(.5f, 36000)] public float itemInterval = 20;
        [Range(0, 1)] public float itemChance = .3f;
        public LootTable mapItems = new();
        [Range(0, 1)] public float backpackChance = .02f;
        [Range(0, 36000)] public float droppedItemLifetime = 30;

        [Header("Supply drop")]
        [Range(5, 300)] public float supplyHeight = 75;
        [Range(.1f, 100)] public float supplyFallSpeed = 4;
        [Range(.1f, 600)] public float supplyFallTime = 17;
        [Range(0, 50)] public int supplyItems = 7;
        [Range(0, 1)] public float supplyShopItemChance = .125f;
        public LootTable supplyLoot = new();

        [Header("End of the match")]
        [Range(0, 60)] public float endDelay = 4;

        [Header("Day and night")]
        [Range(10, 10000000)] public float dayLength = 1200;
        [Range(0, 1)] public float startTime = .5f;
        [Tooltip("Daylight over one day. Both axes go from 0 to 1.")]
        public AnimationCurve daylight = AnimationCurve.Constant(0, 1, 1);

        public int ZombiesInWave(int wave) => firstWaveZombies + zombiesPerWave * (wave - 1);
        public int KillReward(int wave) => (int)(killReward * Mathf.Pow(killRewardGrowth, wave));
    }
}
