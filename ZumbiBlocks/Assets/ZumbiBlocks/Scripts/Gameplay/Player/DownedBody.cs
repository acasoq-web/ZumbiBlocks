using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Lets other players find and revive a downed player by looking at the body.</summary>
    public class DownedBody : MonoBehaviour, IInteractable
    {
        PlayerAvatar player;
        Ragdoll body;
        SphereCollider area;

        public InteractionKind Interaction => InteractionKind.Revive;

        public void Initialise(PlayerAvatar owner, Ragdoll ragdoll)
        {
            player = owner;
            body = ragdoll;
            if (owner.IsOwner)
            {
                // The camera sits between the eyes of the body.
                body.RemoveHead();
                body.Smooth();
            }
            var child = new GameObject("Revive Area") { layer = GameLayers.Interactable };
            child.transform.SetParent(transform, false);
            area = child.AddComponent<SphereCollider>();
            area.isTrigger = true;
            area.radius = .7f;
            area.enabled = !owner.IsOwner;
        }

        void LateUpdate()
        {
            area.transform.position = body.Core.position;
            if (player == null || !player.IsSpawned || player.Life != LifeState.Downed) area.enabled = false;
        }

        public bool CanUse(PlayerAvatar other, float distance) => player.Life == LifeState.Downed && !player.IsBeingRevived;

        public void Interact(PlayerAvatar other)
        {
            player.BeginReviveRpc();
            other.Arms.StartReviving(player);
        }
    }
}
