using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>One kind of zombie. All of them share the model and the animations.</summary>
    public sealed class ZombieKind
    {
        /// <summary>Name that code uses to find the kind.</summary>
        public string key = "";
        public ZombieTuning tuning;
        /// <summary>Part of the zombies of a wave that are of this kind, from 0 to 1. With 0 they only appear when code creates them.</summary>
        public float share;
        /// <summary>First wave that can have zombies of this kind.</summary>
        public int firstWave = 1;
        /// <summary>Size of the body compared to the usual one.</summary>
        public float size = 1;
        /// <summary>Colours of the body and the clothes, or null for the usual ones.</summary>
        public Color[] skins, shirts;
        /// <summary>Components that every zombie of this kind gets. They derive from ZombieAbility.</summary>
        public readonly List<Type> abilities = new();
    }
}
