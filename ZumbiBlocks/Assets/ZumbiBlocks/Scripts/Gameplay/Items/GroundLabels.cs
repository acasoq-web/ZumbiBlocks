using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Objects on the ground whose name is shown on the screen.</summary>
    public static class GroundLabels
    {
        static readonly List<Collectable> all = new();

        public static ReadOnlyItems<Collectable> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => all.Clear();

        public static void Add(Collectable item) => all.Add(item);
        public static void Remove(Collectable item) => all.Remove(item);
    }
}
