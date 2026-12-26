using System;
using Unity.Netcode;
using UnityEngine;

namespace ZumbiBlocks.Data
{
    public enum ItemKind { Firearm, Melee, Consumable, Throwable, Deployable }

    /// <summary>Common data of everything that can be carried in an inventory slot.</summary>
    public abstract class ItemDefinition : ScriptableObject
    {
        [field: Header("Identity")]
        [field: Tooltip("Fixed name of the item. Save files and mods refer to it.")]
        [field: SerializeField] public string Key { get; set; }
        [field: SerializeField] public string DisplayName { get; set; }
        [field: SerializeField] public Texture2D Icon { get; set; }
        [field: Tooltip("Model shown in the hand and on the ground.")]
        [field: SerializeField] public GameObject Model { get; set; }

        [field: Header("Shop")]
        [field: SerializeField, Min(0)] public int Price { get; set; }
        [field: SerializeField, Min(0)] public int SellPrice { get; set; }

        [field: Header("Handling")]
        [field: SerializeField] public string HoldClip { get; set; }
        [field: Tooltip("Sideways distance from the hand to the middle of the model.")]
        [field: SerializeField] public float GripSide { get; set; }
        [field: Tooltip("Cone of light that shines from the item while it is in the hand.")]
        [field: SerializeField] public LightBeam Beam { get; set; }

        /// <summary>Index inside the catalog, used on the network. It depends on the active mods, so it is never saved.</summary>
        [field: NonSerialized] public ushort Id { get; set; }

        public abstract ItemKind Kind { get; }

        /// <summary>True when several units share one slot.</summary>
        public virtual bool Stackable => true;

        /// <summary>Contents of a slot holding a fresh copy of this item.</summary>
        public virtual ItemStack CreateStack() => new(Id, 1, 1);
    }

    /// <summary>Cone of light that belongs to a model. Place and direction are in the axes of the model.</summary>
    [Serializable]
    public struct LightBeam
    {
        public Color color;
        [Min(0)] public float intensity, range;
        [Tooltip("Width of the cone in degrees.")]
        [Range(0, 179)] public float angle;
        [Tooltip("Part of the cone, from 0 to 1, that has the full light.")]
        [Range(0, 1)] public float core;
        public Vector3 origin, direction;

        public readonly bool Shines => intensity > 0 && range > 0;
    }

    /// <summary>One inventory slot. <c>loaded</c> is the magazine content, <c>reserve</c> the spare rounds or unit count.</summary>
    [Serializable]
    public struct ItemStack : INetworkSerializeByMemcpy, IEquatable<ItemStack>
    {
        public const ushort None = ushort.MaxValue;
        public static readonly ItemStack Empty = new(None, 0, 0);

        public ushort item;
        public short loaded, reserve;

        public ItemStack(ushort item, int loaded, int reserve)
        {
            this.item = item;
            this.loaded = (short)loaded;
            this.reserve = (short)reserve;
        }

        public readonly bool IsEmpty => item == None;
        public readonly bool Equals(ItemStack other) => item == other.item && loaded == other.loaded && reserve == other.reserve;
        public readonly override bool Equals(object other) => other is ItemStack stack && Equals(stack);
        public readonly override int GetHashCode() => (item, loaded, reserve).GetHashCode();
    }
}
