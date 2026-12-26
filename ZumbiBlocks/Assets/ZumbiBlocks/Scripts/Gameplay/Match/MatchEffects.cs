using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Lets the server show particles and play sounds on every machine.</summary>
    public class MatchEffects : NetworkBehaviour
    {
        static MatchEffects instance;

        void Awake() => instance = this;

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (instance == this) instance = null;
        }

        public static void PlayForAll(string effect, Vector3 position, Quaternion rotation)
        {
            if (instance != null && instance.IsSpawned) instance.EffectRpc(GameContent.Active.EffectIndex(effect), position, rotation);
        }

        public static void SoundForAll(string cue, Vector3 position)
        {
            if (instance != null && instance.IsSpawned) instance.SoundRpc(GameContent.Active.Sound(cue).Id, position);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void EffectRpc(byte effect, Vector3 position, Quaternion rotation) => EffectPlayer.Play(effect, position, rotation);

        [Rpc(SendTo.ClientsAndHost)]
        void SoundRpc(byte cue, Vector3 position) => SoundPlayer.Play(GameContent.Active.Sound(cue), position);
    }
}
