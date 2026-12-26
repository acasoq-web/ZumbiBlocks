using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Box with a random amount of rounds for the weapon of whoever opens it.</summary>
    public class AmmoCrate : Collectable
    {
        public override InteractionKind Interaction => InteractionKind.Ammo;
        public override string Label => "Ammo Box";
        public override bool CanUse(PlayerAvatar player, float distance) => player.Arms.Inventory.AmmoSlot() >= 0;
        protected override void Give(PlayerAvatar player) => player.ReceiveAmmoRpc(Random.Range(.5f, 1.5f));
    }
}
