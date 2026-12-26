using UnityEngine;

namespace ZumbiBlocks.Data
{
    [CreateAssetMenu(menuName = "ZumbiBlocks/Items/Deployable")]
    public class DeployableDefinition : ItemDefinition
    {
        [field: Header("Placement")]
        [field: Tooltip("Network object created on the ground.")]
        [field: SerializeField] public GameObject PlacedPrefab { get; set; }
        [field: Tooltip("Model shown while choosing the place.")]
        [field: SerializeField] public GameObject PreviewModel { get; set; }
        [field: Tooltip("Position of the preview model relative to the ground point.")]
        [field: SerializeField] public Vector3 PreviewOffset { get; set; }
        [field: Tooltip("Space that has to be free, relative to the ground point.")]
        [field: SerializeField] public Bounds Clearance { get; set; }
        [field: Tooltip("Height of the checked space above the ground point.")]
        [field: SerializeField] public float PlacementHeight { get; set; }
        [field: SerializeField, Range(.05f, 60)] public float PlacementTime { get; set; } = 1.1f;

        public override ItemKind Kind => ItemKind.Deployable;
    }
}
