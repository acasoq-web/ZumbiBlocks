using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Tells which particles and sound an impact on this object produces.</summary>
    public class Surface : MonoBehaviour
    {
        [field: SerializeField] public SurfaceKind Kind { get; internal set; }

        /// <summary>Kind of every triangle of the collider, when they are not all the same.</summary>
        [SerializeField] internal SurfaceKind[] triangles;

        public static SurfaceKind KindOf(RaycastHit hit)
        {
            var surface = hit.collider.GetComponentInParent<Surface>();
            if (surface == null) return SurfaceKind.Default;
            var parts = surface.triangles;
            return parts != null && hit.triangleIndex >= 0 && hit.triangleIndex < parts.Length ? parts[hit.triangleIndex] : surface.Kind;
        }

        public static string EffectFor(RaycastHit hit) => KindOf(hit) switch
        {
            SurfaceKind.Metal => EffectNames.HitMetal,
            SurfaceKind.Wood => EffectNames.HitWood,
            SurfaceKind.Flesh => EffectNames.BloodHit,
            _ => EffectNames.HitDefault
        };
    }
}
