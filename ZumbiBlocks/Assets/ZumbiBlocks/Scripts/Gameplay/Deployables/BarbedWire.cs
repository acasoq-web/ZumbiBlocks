using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Wire that hurts and holds zombies until it is worn out.</summary>
    public class BarbedWire : Trap
    {
        const float Interval = .25f;

        [SerializeField] internal int uses = 40;
        [SerializeField] internal float zombieDamage = 25;
        [SerializeField] internal float playerDamage = 10;

        readonly List<ZombieAgent> inside = new();
        float timer;
        int next;

        protected override void Touched(ZombieAgent zombie) => inside.Add(zombie);

        protected override void Touched(PlayerAvatar player)
        {
            if (timer < Interval) return;
            timer = 0;
            player.TakeDamage(playerDamage, false);
            ShowBlood(player.transform.position);
            Wear();
        }

        void OnTriggerExit(Collider other)
        {
            if (other.TryGetComponent<ZombieAgent>(out var zombie)) inside.Remove(zombie);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            timer += Time.deltaTime;
            if (timer < Interval) return;
            inside.RemoveAll(zombie => zombie == null || !zombie.IsSpawned);
            if (inside.Count == 0) return;
            timer = 0;
            next = (next + 1) % inside.Count;
            var target = inside[next];
            ShowBlood(target.transform.position);
            target.TakeDamage(new DamageInfo { amount = zombieDamage, attacker = MatchController.Nobody, stagger = true, ignoresSurprise = true });
            Wear();
        }

        void ShowBlood(Vector3 victim) =>
            MatchEffects.PlayForAll(EffectNames.BloodSmall, (victim + transform.position) / 2 + Vector3.up * .5f, Quaternion.identity);

        void Wear()
        {
            if (--uses <= 0) NetworkObject.Despawn();
        }
    }
}
