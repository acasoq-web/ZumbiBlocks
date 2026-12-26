using HarmonyLib;
using UnityEngine;
using ZumbiBlocks.Gameplay;

namespace EndlessHunt
{
    /// <summary>Zombies pick the closest player from anywhere, in place of one that they see.</summary>
    [HarmonyPatch(typeof(ZombieAgent), "LookForPlayers")]
    static class EndlessSight
    {
        /// <param name="__instance">The zombie whose method was called.</param>
        /// <param name="limit">Only players closer than this count. The parameter has the same name in the game.</param>
        static bool Prefix(ZombieAgent __instance, float limit)
        {
            foreach (var player in PlayerAvatar.All)
            {
                var distance = Vector3.Distance(player.transform.position, __instance.transform.position);
                if (player == __instance.Target || !player.IsAlive || distance >= limit) continue;
                (limit, __instance.Target) = (distance, player);
            }
            return false;
        }
    }
}
