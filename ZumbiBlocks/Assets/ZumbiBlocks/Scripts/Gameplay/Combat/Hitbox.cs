using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Part of a zombie that can be hit.</summary>
    public class Hitbox : MonoBehaviour
    {
        [field: SerializeField] public ZombieAgent Owner { get; internal set; }
        [field: SerializeField] public bool IsHead { get; internal set; }
    }
}
