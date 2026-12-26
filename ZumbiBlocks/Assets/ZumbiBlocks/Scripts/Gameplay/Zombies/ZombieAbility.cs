using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Base of what makes a kind of zombie special. The component is added to every zombie of the kind on all computers and
    /// removed when the zombie is gone. The server decides, and tells the others with <see cref="Tell"/>.
    /// </summary>
    public abstract class ZombieAbility : MonoBehaviour
    {
        public ZombieAgent Zombie { get; internal set; }
        public bool IsServer => Zombie.IsServer;

        /// <summary>The zombie appeared. Runs on all computers.</summary>
        public virtual void OnSpawned() { }

        /// <summary>The zombie died or the match ended. Runs on all computers.</summary>
        public virtual void OnRemoved() { }

        /// <summary>Runs a few times per second on the server, before the zombie decides what to do.</summary>
        public virtual void OnThink(float interval) { }

        /// <summary>The zombie is about to be hurt. The amount can be changed. Runs on the server.</summary>
        public virtual void OnDamage(ref DamageInfo hit) { }

        /// <summary>The zombie was killed. Runs on the server.</summary>
        public virtual void OnDeath() { }

        /// <summary>Receives what the server sent with <see cref="Tell"/>. Runs on all computers.</summary>
        public virtual void OnMessage(byte message, Vector3 value) { }

        /// <summary>Sends a message about this zombie to all computers, the server included.</summary>
        protected void Tell(byte message, Vector3 value = default) => Zombie.Tell(this, message, value);
    }
}
