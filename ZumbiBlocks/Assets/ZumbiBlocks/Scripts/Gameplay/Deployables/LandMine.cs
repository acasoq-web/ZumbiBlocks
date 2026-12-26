using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Mine that explodes at the first contact.</summary>
    public class LandMine : Trap
    {
        const float ArmingTime = 1;

        [SerializeField] internal BlastSettings blast;

        float armedAt;
        bool exploded;

        public override void OnNetworkSpawn() => armedAt = Time.time + ArmingTime;

        protected override void Touched(ZombieAgent zombie) => Detonate();

        protected override void Touched(PlayerAvatar player)
        {
            // Gives the player who placed it a moment to step away.
            if (player.OwnerClientId != Owner || Time.time > armedAt) Detonate();
        }

        void Detonate()
        {
            if (exploded) return;
            exploded = true;
            Explosion.Detonate(transform.position + Vector3.up * .2f, blast, Owner);
            NetworkObject.Despawn();
        }
    }
}
