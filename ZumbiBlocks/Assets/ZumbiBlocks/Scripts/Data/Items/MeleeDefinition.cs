using UnityEngine;

namespace ZumbiBlocks.Data
{
    [CreateAssetMenu(menuName = "ZumbiBlocks/Items/Melee")]
    public class MeleeDefinition : ItemDefinition
    {
        [field: Header("Attack")]
        [field: SerializeField, Min(0)] public float Damage { get; set; }
        [field: Tooltip("Largest random damage added to a hit.")]
        [field: SerializeField, Min(0)] public float DamageVariation { get; set; }
        [field: SerializeField, Range(.1f, 20)] public float Range { get; set; }
        [field: Tooltip("Blunt weapons push the target back.")]
        [field: SerializeField] public bool Blunt { get; set; }
        [field: SerializeField, Range(.05f, 20)] public float SwingDuration { get; set; }
        [field: Tooltip("Seconds until the hit is checked.")]
        [field: SerializeField, Range(0, 20)] public float HitMoment { get; set; }
        [field: SerializeField] public string AttackClip { get; set; }
        [field: SerializeField, Range(.01f, 50)] public float AttackClipSpeed { get; set; } = 1;

        public override ItemKind Kind => ItemKind.Melee;
        public override bool Stackable => false;
        public override ItemStack CreateStack() => new(Id, 0, 0);
    }
}
