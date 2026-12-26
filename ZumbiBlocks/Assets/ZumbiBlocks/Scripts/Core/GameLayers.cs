using UnityEngine;

namespace ZumbiBlocks.Core
{
    /// <summary>Physics layers and the ray masks built from them. Numbers match the project's tag manager.</summary>
    public static class GameLayers
    {
        public const int World = 6;
        public const int Player = 7;
        public const int Zombie = 8;
        public const int ZombieHitbox = 9;
        public const int Interactable = 10;
        public const int Debris = 11;
        public const int Trap = 12;
        /// <summary>Fallen players, whose limbs rest on each other.</summary>
        public const int Body = 13;

        public static readonly (int index, string name)[] All =
        {
            (World, "World"), (Player, "Player"), (Zombie, "Zombie"), (ZombieHitbox, "ZombieHitbox"),
            (Interactable, "Interactable"), (Debris, "Debris"), (Trap, "Trap"),
            (Body, "Body")
        };

        /// <summary>Layer pairs that collide with each other. Every other pair involving a game layer is ignored.</summary>
        public static readonly (int a, int b)[] Collisions =
        {
            (World, Player), (World, Zombie), (World, Interactable), (World, Debris),
            (Player, Zombie), (Player, Trap), (Zombie, Trap), (World, Body), (Body, Body)
        };

        public const int WorldMask = 1 << World;
        public const int ShotMask = WorldMask | 1 << ZombieHitbox;
        public const int MuzzleBlockMask = WorldMask | 1 << Zombie;
        public const int ZombieAttackMask = WorldMask | 1 << Player;
        public const int InteractMask = 1 << Interactable;
        public const int ZombieMask = 1 << Zombie;

        /// <summary>Assigns a layer to an object and everything below it.</summary>
        public static void SetLayerRecursively(this GameObject target, int layer)
        {
            target.layer = layer;
            foreach (Transform child in target.transform) child.gameObject.SetLayerRecursively(layer);
        }
    }
}
