using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Creates the meshes of plain blocks. They fill a cube of one metre around their centre.</summary>
    static class BlockMesh
    {
        const int CylinderSides = 16;
        const float StepHeight = .25f;
        const int MostSteps = 200;

        /// <summary>Steps of stairs with a given height. Every step is low enough to walk up.</summary>
        public static int StepsFor(float height) => Mathf.Clamp(Mathf.RoundToInt(height / StepHeight), 1, MostSteps);

        public static Mesh Create(BlockShape shape, int steps)
        {
            var builder = new Builder();
            switch (shape)
            {
                case BlockShape.Ramp:
                    AddRamp(builder);
                    break;
                case BlockShape.Stairs:
                    AddStairs(builder, steps);
                    break;
                case BlockShape.Cylinder:
                    AddCylinder(builder);
                    break;
                default:
                    AddBox(builder);
                    break;
            }
            return builder.Finish(shape.ToString());
        }

        static void AddBox(Builder builder)
        {
            foreach (var normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var up = normal.y != 0 ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(normal, up);
                builder.Face((normal - right - up) / 2, (normal - right + up) / 2, (normal + right + up) / 2, (normal + right - up) / 2);
            }
        }

        /// <summary>Rises towards the forward direction.</summary>
        static void AddRamp(Builder builder)
        {
            Vector3 left = new(-.5f, -.5f, -.5f), right = new(.5f, -.5f, -.5f);
            Vector3 backLeft = new(-.5f, -.5f, .5f), backRight = new(.5f, -.5f, .5f), topLeft = new(-.5f, .5f, .5f), topRight = new(.5f, .5f, .5f);
            builder.Face(left, topLeft, topRight, right);
            builder.Face(backRight, topRight, topLeft, backLeft);
            builder.Face(backLeft, left, right, backRight);
            builder.Face(left, backLeft, topLeft);
            builder.Face(right, topRight, backRight);
        }

        static void AddStairs(Builder builder, int steps)
        {
            var size = 1f / steps;
            for (var i = 0; i < steps; i++)
            {
                float near = -.5f + i * size, far = near + size, low = near, high = low + size;
                builder.Face(new(-.5f, low, near), new(-.5f, high, near), new(.5f, high, near), new(.5f, low, near));
                builder.Face(new(-.5f, high, near), new(-.5f, high, far), new(.5f, high, far), new(.5f, high, near));
                builder.Face(new(-.5f, -.5f, far), new(-.5f, high, far), new(-.5f, high, near), new(-.5f, -.5f, near));
                builder.Face(new(.5f, -.5f, near), new(.5f, high, near), new(.5f, high, far), new(.5f, -.5f, far));
            }
            builder.Face(new(.5f, -.5f, .5f), new(.5f, .5f, .5f), new(-.5f, .5f, .5f), new(-.5f, -.5f, .5f));
            builder.Face(new(-.5f, -.5f, .5f), new(-.5f, -.5f, -.5f), new(.5f, -.5f, -.5f), new(.5f, -.5f, .5f));
        }

        static void AddCylinder(Builder builder)
        {
            static Vector3 Edge(int side)
            {
                var angle = side * Mathf.PI * 2 / CylinderSides;
                return new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
            }

            var half = Vector3.up / 2;
            var top = new Vector3[CylinderSides];
            var bottom = new Vector3[CylinderSides];
            for (var i = 0; i < CylinderSides; i++)
            {
                Vector3 first = Edge(i), second = Edge(i + 1);
                // The sides share their normals at the edges, so they look round.
                builder.Face(new[] { first / 2 - half, first / 2 + half, second / 2 + half, second / 2 - half }, new[] { first, first, second, second }, true);
                top[i] = first / 2 + half;
                bottom[CylinderSides - 1 - i] = first / 2 - half;
            }
            builder.Face(top);
            builder.Face(bottom);
        }

        /// <summary>Collects flat faces. Their corners are given clockwise, as seen from outside.</summary>
        sealed class Builder
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<int> triangles = new();

            public void Face(params Vector3[] corners)
            {
                var normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]).normalized;
                var same = new Vector3[corners.Length];
                for (var i = 0; i < same.Length; i++) same[i] = normal;
                Face(corners, same, false);
            }

            public void Face(Vector3[] corners, Vector3[] directions, bool reversed)
            {
                var first = vertices.Count;
                vertices.AddRange(corners);
                normals.AddRange(directions);
                for (var i = 2; i < corners.Length; i++)
                {
                    triangles.Add(first);
                    triangles.Add(first + (reversed ? i : i - 1));
                    triangles.Add(first + (reversed ? i - 1 : i));
                }
            }

            public Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, new Vector2[vertices.Count]);
                mesh.SetTriangles(triangles, 0);
                return mesh;
            }
        }
    }
}
