using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Finds the ground where zombies can walk.</summary>
    public static class MapNavigation
    {
        const float SmallestRegion = 4;

        /// <summary>Looks at the colliders below an object. Building again takes the place of the last result.</summary>
        public static NavMeshData Build(GameObject world)
        {
            if (world.TryGetComponent<NavMeshSurface>(out var surface)) Free(surface);
            else surface = world.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = GameLayers.WorldMask;
            surface.minRegionArea = SmallestRegion;
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            return surface.navMeshData;
        }

        public static void Remove(GameObject world)
        {
            if (!world.TryGetComponent<NavMeshSurface>(out var surface)) return;
            Free(surface);
            Object.Destroy(surface);
        }

        static void Free(NavMeshSurface surface)
        {
            var data = surface.navMeshData;
            surface.RemoveData();
            surface.navMeshData = null;
            if (data != null) Object.Destroy(data);
        }
    }
}
