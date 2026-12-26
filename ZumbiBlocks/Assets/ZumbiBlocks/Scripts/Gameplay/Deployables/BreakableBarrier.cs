using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Barricade or sandbags that stop zombies until they are destroyed.</summary>
    public class BreakableBarrier : Deployable
    {
        [SerializeField] internal float strength = 1000;

        public float Strength => strength;

        public void TakeDamage(float amount)
        {
            if (!IsServer || !IsSpawned) return;
            strength -= amount;
            if (strength > 0) return;
            MatchEffects.SoundForAll(SoundNames.BreakWood, transform.position);
            MatchEffects.PlayForAll(EffectNames.HitWood, transform.position + Vector3.up, Quaternion.LookRotation(Vector3.up));
            NetworkObject.Despawn();
        }
    }
}
