using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Finds the object the local player is looking at.</summary>
    public class PlayerInteractor : MonoBehaviour
    {
        PlayerAvatar avatar;

        /// <summary>Usable object in front of the player, or null.</summary>
        public IInteractable Target { get; private set; }

        void Awake() => avatar = GetComponent<PlayerAvatar>();

        void OnDisable() => Target = null;

        void Update()
        {
            Target = null;
            if (avatar.Motor.HandsBusy) return;
            if (!Physics.Raycast(avatar.Look.View, out var hit, PlayerAvatar.Tuning.interactRange, GameLayers.InteractMask, QueryTriggerInteraction.Collide)) return;
            var target = hit.collider.GetComponentInParent<IInteractable>();
            if (target != null && target.CanUse(avatar, hit.distance)) Target = target;
        }
    }
}
