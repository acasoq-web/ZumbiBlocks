namespace ZumbiBlocks.Gameplay
{
    /// <summary>Kinds of interaction. The order matches the icons shown by the interface.</summary>
    public enum InteractionKind { Item, Revive, Ammo, Supply, Ladder }

    /// <summary>Something a player can use by looking at it.</summary>
    public interface IInteractable
    {
        InteractionKind Interaction { get; }
        bool CanUse(PlayerAvatar player, float distance);
        void Interact(PlayerAvatar player);
    }
}
