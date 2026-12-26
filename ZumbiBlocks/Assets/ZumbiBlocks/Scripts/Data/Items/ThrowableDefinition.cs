using UnityEngine;

namespace ZumbiBlocks.Data
{
    [CreateAssetMenu(menuName = "ZumbiBlocks/Items/Throwable")]
    public class ThrowableDefinition : ItemDefinition
    {
        [field: Header("Throw")]
        [field: Tooltip("Speed at full charge, in metres per second.")]
        [field: SerializeField, Range(0, 200)] public float ThrowSpeed { get; set; }

        [field: Header("Explosion")]
        [field: SerializeField] public bool Explodes { get; set; }
        [field: SerializeField, Range(0, 600)] public float FuseTime { get; set; }
        [field: SerializeField] public BlastSettings Blast { get; set; }

        [field: Header("Light")]
        [field: SerializeField] public bool EmitsLight { get; set; }
        [field: SerializeField] public Color LightColor { get; set; } = Color.white;
        [field: SerializeField, Range(0, 100)] public float LightIntensity { get; set; }
        [field: SerializeField, Range(0, 200)] public float LightRange { get; set; }
        [field: Tooltip("Seconds the light lasts after being thrown.")]
        [field: SerializeField, Range(0, 3600)] public float GroundLifetime { get; set; }
        [field: Tooltip("Seconds the light lasts when hung on the belt.")]
        [field: SerializeField, Range(0, 3600)] public float BeltLifetime { get; set; }
        [field: SerializeField] public string BurnEffect { get; set; }

        public override ItemKind Kind => ItemKind.Throwable;
    }

    [System.Serializable]
    public struct BlastSettings
    {
        public float damage;
        [Range(0, 200)] public float radius;
        public float push;
        public string effect;
    }
}
