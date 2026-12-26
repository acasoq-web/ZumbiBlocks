using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>A sound with its volume, pitch and hearing distance.</summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Sound Cue")]
    public class SoundCue : ScriptableObject
    {
        [field: SerializeField] public AudioClip[] Clips { get; set; }
        [field: SerializeField, Range(0, 1)] public float Volume { get; set; } = 1;
        [field: SerializeField, Min(.05f)] public Vector2 Pitch { get; set; } = Vector2.one;
        [field: SerializeField, Range(.1f, 1000)] public float MinDistance { get; set; } = 1;
        [field: SerializeField, Range(1, 2000)] public float MaxDistance { get; set; } = 20;

        /// <summary>Index inside the content list, used on the network.</summary>
        [field: System.NonSerialized] public byte Id { get; set; }
    }
}
