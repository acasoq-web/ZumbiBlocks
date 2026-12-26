using UnityEngine;

namespace ZumbiBlocks.Data
{
    [CreateAssetMenu(menuName = "ZumbiBlocks/Items/Consumable")]
    public class ConsumableDefinition : ItemDefinition
    {
        [field: Header("Effect")]
        [field: SerializeField, Min(0)] public float Healing { get; set; }
        [field: SerializeField] public bool StopsBleeding { get; set; }
        [field: SerializeField] public bool CallsSupplies { get; set; }

        [field: Header("Use")]
        [field: SerializeField, Range(.05f, 60)] public float Duration { get; set; } = 1;
        [field: SerializeField] public string UseClip { get; set; }
        [field: Tooltip("The arms keep following the view while the item is used.")]
        [field: SerializeField] public bool ArmsFollowView { get; set; }

        public override ItemKind Kind => ItemKind.Consumable;
    }
}
