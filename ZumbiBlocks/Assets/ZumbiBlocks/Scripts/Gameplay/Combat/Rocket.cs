using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Rocket in flight. Every machine flies its own copy, only the server's copy explodes.</summary>
    public class Rocket : MonoBehaviour
    {
        const float Radius = .07f;
        const float Lifetime = 5;
        const float BigBlast = 8;

        ParticleSystem trail;
        FirearmDefinition weapon;
        ulong shooter;
        bool authority;
        float age;

        public static void Launch(FirearmDefinition weapon, Vector3 position, Vector3 direction, ulong shooter, bool authority)
        {
            var holder = new GameObject("Rocket");
            holder.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            // Models point along their X axis.
            Instantiate(weapon.ProjectileModel, holder.transform).transform.localRotation = Quaternion.Euler(0, -90, 0);
            var rocket = holder.AddComponent<Rocket>();
            rocket.weapon = weapon;
            rocket.shooter = shooter;
            rocket.authority = authority;
            var content = GameContent.Active;
            rocket.trail = Instantiate(content.Effects[content.EffectIndex(EffectNames.RocketTrail)], holder.transform, false);
            rocket.trail.Play(true);
        }

        void Update()
        {
            var step = weapon.ProjectileSpeed * Time.deltaTime;
            var back = Mathf.Min(BulletSystem.LookBack, weapon.ProjectileSpeed * age);
            if (Physics.SphereCast(transform.position - transform.forward * back, Radius, transform.forward, out var hit, step + back, GameLayers.ShotMask, QueryTriggerInteraction.Ignore))
            {
                Finish(hit.point + hit.normal * .1f);
                return;
            }
            transform.position += transform.forward * step;
            age += Time.deltaTime;
            if (age > Lifetime) Finish(transform.position);
        }

        void Finish(Vector3 position)
        {
            if (authority)
                Explosion.Detonate(position, new BlastSettings
                {
                    damage = weapon.Damage,
                    radius = weapon.BlastRadius,
                    push = weapon.Push,
                    effect = weapon.BlastRadius > BigBlast ? EffectNames.ExplosionBig : EffectNames.Explosion
                }, shooter);
            // The smoke stays in the air after the rocket is gone.
            trail.transform.SetParent(null, true);
            trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(trail.gameObject, 2);
            Destroy(gameObject);
        }
    }
}
