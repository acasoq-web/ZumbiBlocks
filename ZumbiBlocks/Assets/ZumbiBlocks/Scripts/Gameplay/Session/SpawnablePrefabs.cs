using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Network prefabs that mods add to the ones of the game. The server can then spawn copies of them for everyone. The players
    /// of a match need the same prefabs, so a mod that adds one cannot be marked as "clientSide".
    /// </summary>
    public static class SpawnablePrefabs
    {
        static readonly List<GameObject> prefabs = new();
        static readonly List<NetworkPrefab> registered = new();
        static NetworkPrefabs known;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            prefabs.Clear();
            registered.Clear();
            known = null;
        }

        /// <summary>Prefabs of mods that were turned off disappear right after the content was replaced.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Listen() => GameContent.Changed += Withdraw;

        /// <summary>
        /// Adds a prefab, usually when the mod is loaded. It counts from the next match on, and leaves the list by itself when the
        /// mod that made it is turned off.
        /// </summary>
        /// <param name="key">
        /// Name that no other prefab has. Only needed for objects that were put together by code, not for prefabs from an asset
        /// bundle.
        /// </param>
        public static void Add(GameObject prefab, string key = null)
        {
            if (!prefab.TryGetComponent<NetworkObject>(out var identity)) identity = prefab.AddComponent<NetworkObject>();
            if (!string.IsNullOrEmpty(key)) JsonUtility.FromJsonOverwrite($"{{\"GlobalObjectIdHash\":{Hash(key)}}}", identity);
            else if (identity.PrefabIdHash == 0) throw new System.ArgumentException($"The prefab {prefab.name} needs a key.", nameof(key));
            if (!prefabs.Contains(prefab)) prefabs.Add(prefab);
        }

        /// <summary>Gives the current list to the network, which must not be running.</summary>
        internal static void Apply(NetworkManager network)
        {
            Withdraw();
            known = network.NetworkConfig.Prefabs;
            prefabs.RemoveAll(prefab => prefab == null);
            foreach (var prefab in prefabs)
            {
                var entry = new NetworkPrefab { Prefab = prefab };
                if (known.Add(entry)) registered.Add(entry);
            }
        }

        /// <summary>Takes the prefabs of mods from the network until the next match.</summary>
        static void Withdraw()
        {
            foreach (var entry in registered)
                if (entry.Prefab != null) known.Remove(entry);
            registered.Clear();
        }

        /// <summary>Number for a name that is the same on every computer.</summary>
        static uint Hash(string key)
        {
            var hash = 2166136261;
            foreach (var letter in key) hash = unchecked((hash ^ letter) * 16777619);
            return hash;
        }
    }
}
