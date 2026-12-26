using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Server side check of the hits reported by a client. It limits how many hits a weapon can cause over time
    /// and only accepts weapons the player is holding or has just put away.
    /// </summary>
    public class AttackValidator
    {
        const float Tolerance = 1.25f;
        const float BurstSeconds = .75f;
        const float FlightTime = 4;

        ushort current = ItemStack.None, previous = ItemStack.None;
        float changedAt, budget, lastTime;

        public void WeaponChanged(ushort item, float time)
        {
            if (item == current) return;
            previous = current;
            current = item;
            changedAt = time;
        }

        public bool Accept(ushort item, ItemDefinition definition, float time)
        {
            if (item != current && (item != previous || time - changedAt > FlightTime)) return false;
            var hitsPerSecond = definition switch
            {
                FirearmDefinition firearm => firearm.ShotsPerSecond * firearm.Pellets,
                MeleeDefinition melee => 1 / melee.SwingDuration,
                _ => 0f
            } * Tolerance;
            if (hitsPerSecond <= 0) return false;
            var limit = Mathf.Max(definition is FirearmDefinition gun ? gun.Pellets : 1, hitsPerSecond * BurstSeconds) + 1;
            budget = Mathf.Min(limit, budget + (time - lastTime) * hitsPerSecond);
            lastTime = time;
            if (budget < 1) return false;
            budget--;
            return true;
        }
    }
}
