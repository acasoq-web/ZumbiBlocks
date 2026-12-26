using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>Colours and beards available for characters.</summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Appearance Palette")]
    public class AppearancePalette : ScriptableObject
    {
        [field: SerializeField] public Color[] Skins { get; set; }
        [field: SerializeField] public Color[] Shirts { get; set; }
        [field: SerializeField] public Color[] Hairs { get; set; }
        [field: SerializeField] public GameObject[] Beards { get; set; }
        [field: SerializeField] public Color[] ZombieSkins { get; set; }
        [field: SerializeField] public Color[] ZombieShirts { get; set; }
    }
}
