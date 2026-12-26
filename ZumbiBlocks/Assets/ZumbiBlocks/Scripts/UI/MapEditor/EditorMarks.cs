using System;
using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Data;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.UI
{
    /// <summary>Draws lines, handles and coloured shapes over the scene for one frame. Only the camera of the editor sees them.</summary>
    sealed class EditorMarks : IDisposable
    {
        const int RingSides = 64, ConeSides = 12;
        const int GridCells = 60, StrongLine = 10;

        static readonly int colorProperty = Shader.PropertyToID("_BaseColor");

        readonly Camera camera;
        readonly Material behind, front;
        readonly MaterialPropertyBlock block = new();
        readonly Mesh line = Lines(new List<Vector3> { Vector3.zero, Vector3.forward }), circle = Lines(CircleLines());
        readonly Mesh box = Lines(BoxLines()), ring = Lines(RingLines()), cone = Cone(), fineGrid = Lines(GridLines(false)), strongGrid = Lines(GridLines(true));
        readonly Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

        /// <param name="behind">Material that solid objects hide.</param>
        /// <param name="front">Material that is drawn in front of everything.</param>
        public EditorMarks(Camera camera, Material behind, Material front) => (this.camera, this.behind, this.front) = (camera, behind, front);

        public void Dispose()
        {
            foreach (var mesh in new[] { line, circle, box, ring, cone, fineGrid, strongGrid }) Object.Destroy(mesh);
        }

        // ---------------------------------------------------------------- drawing

        public void Draw(Mesh mesh, Matrix4x4 matrix, Color color, bool inFront = false)
        {
            block.SetColor(colorProperty, color);
            var settings = new RenderParams(inFront ? front : behind) { camera = camera, matProps = block };
            for (var part = 0; part < mesh.subMeshCount; part++) Graphics.RenderMesh(settings, mesh, part, matrix);
        }

        /// <summary>Colours the visible faces of an object.</summary>
        public void Tint(GameObject target, Color color)
        {
            foreach (var part in target.GetComponentsInChildren<MeshFilter>())
                if (part.sharedMesh != null) Draw(part.sharedMesh, part.transform.localToWorldMatrix, color);
        }

        /// <summary>Edges of a box.</summary>
        public void Box(Bounds limits, Vector3 position, Quaternion rotation, Color color, bool inFront = false) =>
            Draw(box, Matrix4x4.TRS(position + rotation * limits.center, rotation, limits.size), color, inFront);

        public void Cube(Vector3 position, Quaternion rotation, float size, Color color) => Draw(cube, Matrix4x4.TRS(position, rotation, Vector3.one * size), color, true);

        public void Arrow(Vector3 start, Vector3 direction, float length, Color color)
        {
            var turn = Quaternion.LookRotation(direction, Mathf.Abs(direction.y) > .9f ? Vector3.forward : Vector3.up);
            var width = length * .025f;
            Draw(cube, Matrix4x4.TRS(start + direction * (length * .43f), turn, new Vector3(width, width, length * .86f)), color, true);
            Draw(cone, Matrix4x4.TRS(start + direction * (length * .82f), turn, new Vector3(length * .13f, length * .13f, length * .24f)), color, true);
        }

        public void Ring(Vector3 centre, Vector3 axis, float radius, Color color) =>
            Draw(ring, Matrix4x4.TRS(centre, Quaternion.FromToRotation(Vector3.up, axis), Vector3.one * radius), color, true);

        /// <summary>Limits of the light of a lamp.</summary>
        public void Reach(MapObject lamp)
        {
            var color = Color.Lerp(lamp.color, Color.white, .3f);
            color.a = .75f;
            if (lamp.light == LampShape.Point)
            {
                foreach (var turn in new[] { Quaternion.identity, Quaternion.Euler(90, 0, 0), Quaternion.Euler(0, 0, 90) })
                    Draw(circle, Matrix4x4.TRS(lamp.position, turn, Vector3.one * lamp.range), color);
                return;
            }
            const int sides = 4;
            var half = lamp.cone / 2;
            var (depth, radius) = (lamp.range * Mathf.Cos(half * Mathf.Deg2Rad), lamp.range * Mathf.Sin(half * Mathf.Deg2Rad));
            Draw(circle, Matrix4x4.TRS(lamp.position + lamp.Rotation * Vector3.forward * depth, lamp.Rotation * Quaternion.Euler(90, 0, 0), Vector3.one * radius), color);
            for (var side = 0; side < sides; side++)
                Draw(line, Matrix4x4.TRS(lamp.position, lamp.Rotation * Quaternion.Euler(0, 0, side * 360f / sides) * Quaternion.Euler(half, 0, 0), Vector3.one * lamp.range), color);
        }

        /// <summary>Grid around the camera at a height.</summary>
        public void Grid(float height, float step)
        {
            var place = camera.transform.position;
            var large = step * StrongLine;
            var centre = new Vector3(Mathf.Round(place.x / large) * large, height, Mathf.Round(place.z / large) * large);
            var matrix = Matrix4x4.TRS(centre, Quaternion.identity, Vector3.one * step);
            Draw(fineGrid, matrix, new Color(1, 1, 1, .13f));
            Draw(strongGrid, matrix, new Color(1, 1, 1, .35f));
        }

        // ---------------------------------------------------------------- shapes

        static Mesh Lines(List<Vector3> points)
        {
            var mesh = new Mesh { name = "Lines", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(points);
            var up = new Vector3[points.Count];
            Array.Fill(up, Vector3.up);
            mesh.SetNormals(up);
            var order = new int[points.Count];
            for (var i = 0; i < order.Length; i++) order[i] = i;
            mesh.SetIndices(order, MeshTopology.Lines, 0);
            return mesh;
        }

        static List<Vector3> BoxLines()
        {
            var points = new List<Vector3>();
            for (var axis = 0; axis < 3; axis++)
                for (var corner = 0; corner < 4; corner++)
                {
                    var start = new Vector3 { [axis] = -.5f, [(axis + 1) % 3] = (corner & 1) - .5f, [(axis + 2) % 3] = (corner >> 1) - .5f };
                    var end = start;
                    end[axis] = .5f;
                    points.Add(start);
                    points.Add(end);
                }
            return points;
        }

        static Vector3 OnCircle(int side, int sides)
        {
            var angle = side * Mathf.PI * 2 / sides;
            return new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
        }

        static List<Vector3> CircleLines(float radius = 1)
        {
            var points = new List<Vector3>();
            for (var side = 0; side < RingSides; side++)
            {
                points.Add(OnCircle(side, RingSides) * radius);
                points.Add(OnCircle(side + 1, RingSides) * radius);
            }
            return points;
        }

        /// <summary>Several circles close to each other look like a thick line.</summary>
        static List<Vector3> RingLines()
        {
            var points = new List<Vector3>();
            for (var line = -2; line <= 2; line++) points.AddRange(CircleLines(1 + line * .004f));
            return points;
        }

        static List<Vector3> GridLines(bool strong)
        {
            var points = new List<Vector3>();
            for (var i = -GridCells; i <= GridCells; i++)
            {
                if (i % StrongLine == 0 != strong) continue;
                points.Add(new Vector3(i, 0, -GridCells));
                points.Add(new Vector3(i, 0, GridCells));
                points.Add(new Vector3(-GridCells, 0, i));
                points.Add(new Vector3(GridCells, 0, i));
            }
            return points;
        }

        /// <summary>Points forward.</summary>
        static Mesh Cone()
        {
            var points = new List<Vector3>();
            static Vector3 Edge(int side)
            {
                var place = OnCircle(side, ConeSides) / 2;
                return new Vector3(place.x, place.z, 0);
            }
            for (var side = 0; side < ConeSides; side++)
            {
                points.Add(Vector3.forward);
                points.Add(Edge(side + 1));
                points.Add(Edge(side));
                points.Add(Vector3.zero);
                points.Add(Edge(side));
                points.Add(Edge(side + 1));
            }
            var mesh = new Mesh { name = "Cone", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(points);
            var order = new int[points.Count];
            for (var i = 0; i < order.Length; i++) order[i] = i;
            mesh.SetTriangles(order, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
