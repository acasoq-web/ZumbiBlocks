using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>Creates, stops and removes zombies.</summary>
    class ZombieMods
    {
        /// <summary>Health of zombies that cannot die. Damage is still measured from it.</summary>
        public const float EndlessHealth = 100000;

        /// <summary>A zombie needs this time to take the pose of its state before it is stopped.</summary>
        const float PoseTime = .4f;

        readonly ModSettings settings;
        readonly HashSet<ZombieAgent> frozen = new();
        readonly List<ZombieAgent> targets = new();

        public ZombieMods(ModSettings settings) => this.settings = settings;

        public void Update()
        {
            if (!PlayerMods.IsHost || ZombieDirector.Instance == null)
            {
                frozen.Clear();
                return;
            }
            foreach (var zombie in ZombieDirector.Instance.Zombies)
            {
                if (settings.ignorePlayers && zombie.Target != null) zombie.Target = null;
                // Zombies are reused, so one that comes out of the ground has to move even if it was stopped before.
                if (settings.freezeZombies && !zombie.IsRising) Freeze(zombie);
                else if (frozen.Contains(zombie)) Release(zombie);
            }
            if (settings.freezeZombies || frozen.Count == 0) return;
            foreach (var zombie in new List<ZombieAgent>(frozen)) Release(zombie);
        }

        void Freeze(ZombieAgent zombie)
        {
            if (!frozen.Contains(zombie) && zombie.StateTime < PoseTime) return;
            if (frozen.Add(zombie)) Hold(zombie, true);
        }

        void Release(ZombieAgent zombie)
        {
            frozen.Remove(zombie);
            if (zombie != null) Hold(zombie, false);
        }

        static void Hold(ZombieAgent zombie, bool hold)
        {
            zombie.enabled = !hold;
            var agent = zombie.GetComponent<NavMeshAgent>();
            if (agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                agent.isStopped = hold;
                if (hold) agent.velocity = Vector3.zero;
            }
            var body = zombie.GetComponentInChildren<CharacterAnimator>(true);
            body.enabled = !hold;
            if (body.Animator != null) body.Animator.enabled = !hold;
        }

        // ---------------------------------------------------------------- creating

        /// <summary>Creates a zombie at a point of the ground and makes it face the player.</summary>
        public bool SpawnAt(Vector3 point)
        {
            if (!PlayerMods.IsHost || !NavMesh.SamplePosition(point, out var ground, 5, NavMesh.AllAreas)) return false;
            var zombie = ZombieDirector.Instance.Spawn(settings.spawnWave, settings.spawnKind, ground.position);
            if (zombie == null) return false;
            if (PlayerMods.Alive != null)
            {
                var offset = PlayerMods.Alive.transform.position - ground.position;
                offset.y = 0;
                if (offset.sqrMagnitude > .1f) zombie.transform.rotation = Quaternion.LookRotation(offset);
            }
            if (settings.skipRising) zombie.StateTime = zombie.Kind.tuning.riseTime;
            return true;
        }

        public void SpawnAtAim()
        {
            if (PlayerMods.TryAim(out var point)) SpawnAt(point);
        }

        /// <summary>Creates zombies on a circle around the player.</summary>
        public void SpawnAround(int count, float radius)
        {
            if (PlayerMods.Alive == null) return;
            var centre = PlayerMods.Alive.transform;
            for (var i = 0; i < count; i++)
                SpawnAt(centre.position + Quaternion.Euler(0, i * 360f / count, 0) * centre.forward * (radius + i % 3));
        }

        /// <summary>Creates a row of zombies in front of the player, one every few metres.</summary>
        public void SpawnRange()
        {
            if (PlayerMods.Alive == null) return;
            var body = PlayerMods.Alive.transform;
            for (var i = 1; i <= 6; i++) SpawnAt(body.position + body.forward * (i * 5) + body.right * (i % 2 == 0 ? .8f : -.8f));
        }

        /// <summary>Uses the places and the rising of a normal wave.</summary>
        public void SpawnNormally(int count)
        {
            if (!PlayerMods.IsHost) return;
            for (var i = 0; i < count; i++) ZombieDirector.Instance.Spawn(settings.spawnWave);
        }

        // ---------------------------------------------------------------- removing

        List<ZombieAgent> All()
        {
            targets.Clear();
            if (PlayerMods.IsHost && ZombieDirector.Instance != null) targets.AddRange(ZombieDirector.Instance.Zombies);
            return targets;
        }

        /// <summary>Kills everyone without paying the player.</summary>
        public void KillAll()
        {
            foreach (var zombie in All())
                zombie.TakeDamage(new DamageInfo { amount = EndlessHealth * 10, attacker = MatchController.Nobody, ignoresSurprise = true });
        }

        /// <summary>Takes everyone away without bodies or drops.</summary>
        public void RemoveAll()
        {
            foreach (var zombie in All()) zombie.NetworkObject.Despawn();
        }

        public void StaggerAll()
        {
            foreach (var zombie in All()) zombie.Stagger();
        }

        /// <summary>Brings every zombie close to the player.</summary>
        public void GatherAll()
        {
            if (PlayerMods.Alive == null) return;
            var centre = PlayerMods.Alive.transform.position;
            var all = All();
            for (var i = 0; i < all.Count; i++)
            {
                var place = centre + Quaternion.Euler(0, i * 360f / all.Count, 0) * Vector3.forward * (6 + i % 4 * 1.5f);
                if (!NavMesh.SamplePosition(place, out var ground, 5, NavMesh.AllAreas)) continue;
                all[i].GetComponent<NavMeshAgent>().Warp(ground.position);
                all[i].standing = ground.position;
            }
        }

        public static void Explode(bool big)
        {
            if (!PlayerMods.IsHost || !PlayerMods.TryAim(out var point)) return;
            Explosion.Detonate(point + Vector3.up * .3f, new BlastSettings
            {
                damage = big ? 600 : 250, radius = big ? 12 : 6, push = big ? 300 : 150,
                effect = big ? EffectNames.ExplosionBig : EffectNames.Explosion
            }, PlayerSession.Local.OwnerClientId);
        }
    }
}
