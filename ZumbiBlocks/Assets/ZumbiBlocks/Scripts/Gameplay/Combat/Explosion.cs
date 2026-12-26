using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Applies the damage of a blast on the server and shows it to everyone.</summary>
    public static class Explosion
    {
        const float StunStrength = 20;
        const float StunRangeFactor = 2.5f;

        static readonly List<ZombieAgent> targets = new();

        public static void Detonate(Vector3 position, BlastSettings blast, ulong attacker)
        {
            MatchEffects.PlayForAll(blast.effect, position, Quaternion.identity);
            MatchEffects.SoundForAll(blast.effect == EffectNames.ExplosionBig ? SoundNames.ExplosionBig : SoundNames.Explosion, position);

            var hitSomething = false;
            if (ZombieDirector.Instance != null)
            {
                targets.Clear();
                targets.AddRange(ZombieDirector.Instance.Zombies);
                foreach (var zombie in targets)
                {
                    var centre = zombie.transform.position + Vector3.up * PlayerMotor.CentreHeight;
                    if (!Reaches(position, centre, blast.radius, out var strength) || zombie.IsRising) continue;
                    hitSomething = true;
                    zombie.TakeDamage(new DamageInfo
                    {
                        amount = blast.damage * strength,
                        force = (centre - position).normalized * (blast.push * strength),
                        attacker = attacker,
                        ignoresSurprise = true
                    });
                }
            }

            foreach (var player in PlayerAvatar.All)
            {
                if (!player.IsAlive) continue;
                var centre = player.transform.position + Vector3.up * PlayerMotor.CentreHeight;
                var distance = Vector3.Distance(position, centre);
                if (Reaches(position, centre, blast.radius, out var strength)) player.TakeDamage(blast.damage * strength, false);
                var stun = 1 - distance / (blast.radius * StunRangeFactor);
                if (stun > 0) player.StunRpc(StunStrength * stun);
            }

            if (hitSomething && PlayerAvatar.TryGet(attacker, out var shooter)) shooter.HitMarkerRpc();
        }

        static bool Reaches(Vector3 origin, Vector3 target, float radius, out float strength)
        {
            strength = 1 - Vector3.Distance(origin, target) / radius;
            return strength > 0 && !Physics.Linecast(origin + Vector3.up * .1f, target, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        }
    }

    /// <summary>Damage dealt to a zombie.</summary>
    public struct DamageInfo
    {
        public float amount;
        public Vector3 force;
        public ulong attacker;
        public bool head, stagger;
        /// <summary>The bonus against zombies that have not noticed anyone does not apply.</summary>
        public bool ignoresSurprise;
    }
}
