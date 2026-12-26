using System;
using UnityEngine;
using UnityEngine.AI;
using ZumbiBlocks.Gameplay;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.UI
{
    /// <summary>Ground of the map where zombies can walk, found in the same way as in a match.</summary>
    sealed class WalkableGround : IDisposable
    {
        static readonly Color color = new(.15f, .8f, 1, .38f);
        const float Lift = .06f;

        readonly Transform world;
        Mesh mesh;

        public WalkableGround(Transform world) => this.world = world;

        public void Dispose()
        {
            if (mesh != null) Object.Destroy(mesh);
            if (world != null) MapNavigation.Remove(world.gameObject);
        }

        /// <summary>Finds the ground again after the map changed.</summary>
        public void Find()
        {
            MapNavigation.Build(world.gameObject);
            var ground = NavMesh.CalculateTriangulation();
            if (mesh == null) mesh = new Mesh { name = "Walkable ground", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.Clear();
            mesh.vertices = ground.vertices;
            mesh.triangles = ground.indices;
            mesh.RecalculateNormals();
        }

        public void Draw(EditorMarks marks)
        {
            if (mesh != null) marks.Draw(mesh, Matrix4x4.Translate(Vector3.up * Lift), color);
        }
    }
}
