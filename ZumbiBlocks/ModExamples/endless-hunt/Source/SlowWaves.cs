using HarmonyLib;
using UnityEngine;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace EndlessHunt
{
    /// <summary>
    /// The method "UpdateWaves" of the game creates all zombies of a wave at once. This patch runs before it and lets one zombie
    /// at a time appear.
    /// </summary>
    [HarmonyPatch(typeof(MatchController), "UpdateWaves")]
    static class SlowWaves
    {
        const float Interval = 2;

        static float next;

        /// <param name="___waitingZombies">Field "waitingZombies" of the game. Three underscores give access to a field.</param>
        /// <returns>False keeps the method of the game from running.</returns>
        static bool Prefix(ref int ___waitingZombies)
        {
            if (___waitingZombies <= 0) return true;
            var isFull = ZombieDirector.Instance.Zombies.Count >= GameContent.Active.Match.zombieLimit;
            if (Time.time < next || isFull || !ZombieDirector.Instance.Spawn(MatchController.Instance.Wave)) return false;
            ___waitingZombies--;
            next = Time.time + Interval;
            return false;
        }
    }
}
