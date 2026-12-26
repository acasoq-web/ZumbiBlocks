using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using ZumbiBlocks.Core;
using ZumbiBlocks.Maps;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// Builds a model from a binary glTF file with the surface shader of the game. Reads objects, meshes, colours and
    /// pictures. A material with the name of one of the game is that material, so exported models keep their look and follow
    /// texture mods. Skeletons and animations are ignored. The Z axis is mirrored, because the format uses a right-handed space.
    /// </summary>
    sealed class GlbModel
    {
        const string SurfaceName = "M_Palette";
        const int MostVertices = 100_000, MostObjects = 256;

        readonly GlbFile file;
        readonly Material[] known;
        readonly Material surface;
        readonly Action<Object> own;
        readonly Dictionary<int, (Mesh mesh, Material[] materials)> meshes = new();
        readonly Dictionary<int, Material> materials = new();
        int vertexCount, objectCount;

        /// <param name="known">Materials of the game.</param>
        /// <param name="own">Receives every asset created for the model.</param>
        public GlbModel(GlbFile file, Material[] known, Action<Object> own)
        {
            (this.file, this.known, this.own) = (file, known, own);
            surface = Array.Find(known, material => material.name == SurfaceName);
        }

        public GameObject Create(Transform parent)
        {
            var root = new GameObject("Model");
            root.transform.SetParent(parent, false);
            try
            {
                foreach (var node in Roots()) Add(node, root.transform);
                if (root.GetComponentInChildren<MeshRenderer>(true) == null) throw file.Fail("file.error.glbempty");
                return root;
            }
            catch (Exception error) when (error is ArgumentException or InvalidCastException or OverflowException or FormatException)
            {
                // A value of the description has the wrong type.
                AssetCleaner.Remove(root);
                throw file.Fail("file.error.glb");
            }
            catch (ContentException)
            {
                AssetCleaner.Remove(root);
                throw;
            }
        }

        IEnumerable<int> Roots()
        {
            if (file.Json["scenes"] is JArray { Count: > 0 }) return Children(file.Entry("scenes", (int?)file.Json["scene"] ?? 0), "nodes");
            var nodes = file.Json["nodes"] as JArray ?? throw file.Fail("file.error.glbempty");
            var inner = nodes.OfType<JObject>().SelectMany(node => Children(node, "children")).ToHashSet();
            return Enumerable.Range(0, nodes.Count).Where(index => !inner.Contains(index));
        }

        static IEnumerable<int> Children(JObject entry, string list) => entry[list] is JArray children ? children.Select(child => (int)child).ToArray() : Array.Empty<int>();

        void Add(int index, Transform parent)
        {
            if (++objectCount > MostObjects) throw file.Fail("file.error.glbobjects", MostObjects);
            var node = file.Entry("nodes", index);
            var part = new GameObject(NameOf(node, "Part"));
            part.transform.SetParent(parent, false);
            Place(part.transform, node);
            if (node["mesh"] != null)
            {
                var (mesh, surfaces) = MeshAt((int)node["mesh"]);
                if (mesh != null)
                {
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    part.AddComponent<MeshRenderer>().sharedMaterials = surfaces;
                }
            }
            foreach (var child in Children(node, "children")) Add(child, part.transform);
        }

        /// <summary>Modelling programs add a number to repeated names.</summary>
        static string NameOf(JObject entry, string otherwise) => Regex.Replace((string)entry["name"] ?? otherwise, @"\.\d+$", "");

        static float[] Values(JToken list, int count, float[] otherwise) =>
            list is JArray array && array.Count == count ? array.Select(value => (float)value).ToArray() : otherwise;

        static void Place(Transform part, JObject node)
        {
            if (Values(node["matrix"], 16, null) is { } matrix)
            {
                var values = new Matrix4x4();
                for (var i = 0; i < 16; i++) values[i] = matrix[i];
                var mirror = Matrix4x4.Scale(new Vector3(1, 1, -1));
                values = mirror * values * mirror;
                part.SetLocalPositionAndRotation(values.GetPosition(), values.rotation);
                part.localScale = values.lossyScale;
                return;
            }
            var move = Values(node["translation"], 3, new float[] { 0, 0, 0 });
            var turn = Values(node["rotation"], 4, new float[] { 0, 0, 0, 1 });
            var scale = Values(node["scale"], 3, new float[] { 1, 1, 1 });
            part.SetLocalPositionAndRotation(new Vector3(move[0], move[1], -move[2]), new Quaternion(-turn[0], -turn[1], turn[2], turn[3]).normalized);
            part.localScale = new Vector3(scale[0], scale[1], scale[2]);
        }

        // ---------------------------------------------------------------- meshes

        (Mesh, Material[]) MeshAt(int index)
        {
            if (meshes.TryGetValue(index, out var known)) return known;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var points = new List<Vector2>();
            var faces = new List<int[]>();
            var surfaces = new List<Material>();
            var shaded = true;
            foreach (var primitive in (file.Entry("meshes", index)["primitives"] as JArray ?? new JArray()).OfType<JObject>())
            {
                // Loose edges and points are not drawn.
                if (((int?)primitive["mode"] ?? 4) != 4 || primitive["attributes"]?["POSITION"] == null) continue;
                var first = vertices.Count;
                var positions = file.Numbers((int)primitive["attributes"]["POSITION"], 3, out var count);
                if ((vertexCount += count) > MostVertices) throw file.Fail("file.error.glbsize", MostVertices);
                for (var i = 0; i < count; i++) vertices.Add(new Vector3(positions[i * 3], positions[i * 3 + 1], -positions[i * 3 + 2]));
                Read(primitive["attributes"]["NORMAL"], 3, count, normals, values => new Vector3(values[0], values[1], -values[2]), ref shaded);
                var mapped = true;
                Read(primitive["attributes"]["TEXCOORD_0"], 2, count, points, values => new Vector2(values[0], 1 - values[1]), ref mapped);
                faces.Add(Faces(primitive["indices"], first, count));
                surfaces.Add(MaterialAt((int?)primitive["material"] ?? -1));
            }
            if (vertices.Count == 0) return meshes[index] = (null, null);

            var mesh = new Mesh { name = (string)file.Entry("meshes", index)["name"] ?? "Mesh", indexFormat = vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            own(mesh);
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, points);
            mesh.subMeshCount = faces.Count;
            for (var i = 0; i < faces.Count; i++) mesh.SetTriangles(faces[i], i, false);
            if (shaded) mesh.SetNormals(normals);
            else mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return meshes[index] = (mesh, surfaces.ToArray());
        }

        /// <summary>Reads one kind of data for every vertex, or fills it with zeros when the file does not have it.</summary>
        void Read<T>(JToken accessor, int width, int count, List<T> result, Func<float[], T> convert, ref bool found)
        {
            var values = new float[width];
            float[] numbers = null;
            if (accessor != null)
            {
                numbers = file.Numbers((int)accessor, width, out var length);
                if (length != count) throw file.Fail("file.error.glb");
            }
            else found = false;
            for (var i = 0; i < count; i++)
            {
                if (numbers != null) Array.Copy(numbers, i * width, values, 0, width);
                result.Add(convert(values));
            }
        }

        /// <summary>Corners of the triangles. Mirroring turned them inside out, so their order is reversed.</summary>
        int[] Faces(JToken accessor, int first, int count)
        {
            var corners = accessor != null ? file.Numbers((int)accessor, 1, out _) : Enumerable.Range(0, count).Select(corner => (float)corner).ToArray();
            var faces = new int[corners.Length / 3 * 3];
            for (var i = 0; i < faces.Length; i++)
            {
                var corner = (int)corners[i / 3 * 3 + (2 - i % 3)];
                if (corner >= count) throw file.Fail("file.error.glb");
                faces[i] = first + corner;
            }
            return faces;
        }

        // ---------------------------------------------------------------- materials

        Material MaterialAt(int index)
        {
            if (materials.TryGetValue(index, out var ready)) return ready;
            var source = index >= 0 ? file.Entry("materials", index) : new JObject();
            var name = NameOf(source, "Surface");
            if (Array.Find(known, candidate => candidate.name == name) is { } shared) return materials[index] = shared;
            var look = source["pbrMetallicRoughness"] as JObject ?? new JObject();
            var material = new Material(surface) { name = name };
            own(material);
            var color = Values(look["baseColorFactor"], 4, new float[] { 1, 1, 1, 1 });
            // The file stores colours in linear light.
            var tint = new Color(color[0], color[1], color[2]).gamma;
            tint.a = color[3];
            material.SetTexture("_BaseMap", look["baseColorTexture"]?["index"] is { } texture ? file.Picture((int)texture) : null);
            material.SetTextureOffset("_BaseMap", Vector2.zero);
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetColor("_BaseColor", tint);
            SetShine(material, tint, (float?)look["metallicFactor"] ?? 1, (float?)look["roughnessFactor"] ?? 1);
            if (Values(source["emissiveFactor"], 3, new float[3]).Max() > 0) material.SetFloat("_Glow", 1);
            if ((bool?)source["doubleSided"] == true) material.SetFloat("_Cull", (float)CullMode.Off);
            switch ((string)source["alphaMode"])
            {
                case "MASK":
                    material.SetFloat("_AlphaClip", 1);
                    material.SetFloat("_Cutoff", Mathf.Clamp01((float?)source["alphaCutoff"] ?? .5f));
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                    break;
                case "BLEND":
                    material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_ZWrite", 0);
                    material.renderQueue = (int)RenderQueue.Transparent;
                    material.SetShaderPassEnabled("ShadowCaster", false);
                    break;
            }
            return materials[index] = material;
        }

        /// <summary>Smooth metals get sharp highlights in their own colour. Everything else stays matt, like the rest of the game.</summary>
        static void SetShine(Material material, Color color, float metal, float roughness)
        {
            var smooth = 1 - Mathf.Clamp01(roughness);
            var shine = color * (Mathf.Clamp01(metal) * smooth);
            shine.a = Mathf.Max(.05f, smooth);
            material.SetTexture("_ShineMap", null);
            material.SetColor("_ShineColor", shine);
        }
    }
}
