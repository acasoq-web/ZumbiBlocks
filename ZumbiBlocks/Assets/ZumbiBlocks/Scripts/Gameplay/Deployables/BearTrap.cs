using Unity.Netcode;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Trap that snaps once and kills whatever stepped on it.</summary>
    public class BearTrap : Trap
    {
        const float DisappearTime = 20;
        const float Damage = 10000;

        [SerializeField] internal Animator jaws;
        [SerializeField] internal AnimationClip snapClip;
        [SerializeField] internal float snapSpeed = 1;

        readonly NetworkVariable<bool> closed = new();
        PlayableGraph graph;

        public override void OnNetworkSpawn()
        {
            closed.OnValueChanged += (_, _) => Snap();
            if (closed.Value) Snap();
        }

        protected override void Touched(ZombieAgent zombie)
        {
            if (!Close()) return;
            zombie.TakeDamage(new DamageInfo { amount = Damage, attacker = Owner, ignoresSurprise = true });
        }

        protected override void Touched(PlayerAvatar player)
        {
            if (Close()) player.TakeDamage(Damage, false);
        }

        bool Close()
        {
            if (closed.Value) return false;
            closed.Value = true;
            Invoke(nameof(Remove), DisappearTime);
            return true;
        }

        void Remove()
        {
            if (IsSpawned) NetworkObject.Despawn();
        }

        void Snap()
        {
            if (graph.IsValid()) return;
            AnimationPlayableUtilities.PlayClip(jaws, snapClip, out graph).SetSpeed(snapSpeed);
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
