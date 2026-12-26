using Unity.Netcode;
using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Object placed on the ground by a player.</summary>
    public abstract class Deployable : NetworkBehaviour
    {
        /// <summary>Client that placed the object and receives its kills. Known only by the server.</summary>
        public ulong Owner { get; set; }
    }

    /// <summary>Base of the traps that react to whoever walks into them. Contacts are handled on the server.</summary>
    public abstract class Trap : Deployable
    {
        void OnTriggerEnter(Collider other)
        {
            if (!IsSpawned || !IsServer) return;
            if (other.TryGetComponent<ZombieAgent>(out var zombie))
            {
                if (!zombie.IsRising) Touched(zombie);
            }
            else if (other.TryGetComponent<PlayerAvatar>(out var player) && player.IsAlive) Touched(player);
        }

        protected abstract void Touched(ZombieAgent zombie);
        protected abstract void Touched(PlayerAvatar player);
    }
}
