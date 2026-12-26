using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace ZumbiBlocks.Editor
{
    /// <summary>
    /// Saves a model as a binary glTF file, which modelling programs open. The Z axis is mirrored, because the format uses
    /// a right-handed space; reading a mod does the opposite.
    /// </summary>
    sealed class GlbWriter
    {
        const uint Magic = 0x46546C67, JsonChunk = 0x4E4F534A, BinaryChunk = 0x004E4942;
        const int FloatType = 5126, IndexType = 5125;

        readonly MemoryStream data = new();
        readonly JArray nodes = new(), meshes = new(), materials = new(), textures = new(), images = new(), accessors = new(), views = new();
        readonly Dictionary<Material, int> materialIndices = new();
        readonly Dictionary<Texture, int> textureIndices = new();
        bool transforms;

        public static void Write(GameObject model, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, new GlbWriter().Convert(model));
        }

        public static byte[] ToBytes(GameObject model) => new GlbWriter().Convert(model);

        byte[] Convert(GameObject model)
        {
            var root = AddNode(model.transform);
            var json = new JObject
            {
                ["asset"] = new JObject { ["version"] = "2.0", ["generator"] = "ZumbiBlocks" },
                ["scene"] = 0,
                ["scenes"] = new JArray(new JObject { ["nodes"] = new JArray(root) }),
                ["nodes"] = nodes
            };
            // Empty lists are not allowed.
            foreach (var (name, list) in new[] { ("meshes", meshes), ("materials", materials), ("textures", textures), ("images", images), ("accessors", accessors), ("bufferViews", views) })
                if (list.Count > 0) json[name] = list;
            if (transforms) json["extensionsUsed"] = new JArray("KHR_texture_transform");
            if (data.Length > 0) json["buffers"] = new JArray(new JObject { ["byteLength"] = data.Length });
            return Pack(Encoding.UTF8.GetBytes(json.ToString(Newtonsoft.Json.Formatting.None)), data.ToArray());
        }

        static byte[] Pack(byte[] json, byte[] binary)
        {
            static int Padded(int length) => (length + 3) / 4 * 4;
            var result = new MemoryStream();
            var writer = new BinaryWriter(result);
            writer.Write(Magic);
            writer.Write(2u);
            writer.Write((uint)(12 + 8 + Padded(json.Length) + (binary.Length > 0 ? 8 + Padded(binary.Length) : 0)));
            void Chunk(byte[] content, uint kind, byte filler)
            {
                writer.Write((uint)Padded(content.Length));
                writer.Write(kind);
                writer.Write(content);
                for (var i = content.Length; i < Padded(content.Length); i++) writer.Write(filler);
            }
            Chunk(json, JsonChunk, (byte)' ');
            if (binary.Length > 0) Chunk(binary, BinaryChunk, 0);
            return result.ToArray();
        }

        int AddNode(Transform part)
        {
            var (move, turn, scale) = (part.localPosition, part.localRotation, part.localScale);
            var node = new JObject
            {
                ["name"] = part.name,
                ["translation"] = new JArray(move.x, move.y, -move.z),
                ["rotation"] = new JArray(-turn.x, -turn.y, turn.z, turn.w),
                ["scale"] = new JArray(scale.x, scale.y, scale.z)
            };
            if (part.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null && part.TryGetComponent<MeshRenderer>(out var renderer))
                node["mesh"] = AddMesh(filter.sharedMesh, renderer.sharedMaterials);
            var children = new JArray(part.Cast<Transform>().Select(child => (object)AddNode(child)).ToArray());
            if (children.Count > 0) node["children"] = children;
            nodes.Add(node);
            return nodes.Count - 1;
        }

        // ---------------------------------------------------------------- meshes

        int AddMesh(Mesh mesh, Material[] surfaces)
        {
            // Also works for meshes that keep no copy for the processor.
            using var all = MeshUtility.AcquireReadOnlyMeshData(mesh);
            var source = all[0];
            using var positions = new Unity.Collections.NativeArray<Vector3>(source.vertexCount, Unity.Collections.Allocator.Temp);
            using var normals = new Unity.Collections.NativeArray<Vector3>(source.vertexCount, Unity.Collections.Allocator.Temp);
            using var points = new Unity.Collections.NativeArray<Vector2>(source.vertexCount, Unity.Collections.Allocator.Temp);
            source.GetVertices(positions);
            var attributes = new JObject { ["POSITION"] = AddNumbers(positions.SelectMany(point => new[] { point.x, point.y, -point.z }), "VEC3", source.vertexCount) };
            var accessor = (JObject)accessors.Last;
            accessor["min"] = new JArray(positions.Min(point => point.x), positions.Min(point => point.y), positions.Min(point => -point.z));
            accessor["max"] = new JArray(positions.Max(point => point.x), positions.Max(point => point.y), positions.Max(point => -point.z));
            if (source.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal))
            {
                source.GetNormals(normals);
                attributes["NORMAL"] = AddNumbers(normals.SelectMany(normal => new[] { normal.x, normal.y, -normal.z }), "VEC3", source.vertexCount);
            }
            if (source.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
            {
                source.GetUVs(0, points);
                attributes["TEXCOORD_0"] = AddNumbers(points.SelectMany(point => new[] { point.x, 1 - point.y }), "VEC2", source.vertexCount);
            }
            var primitives = new JArray();
            for (var part = 0; part < source.subMeshCount; part++)
            {
                using var corners = new Unity.Collections.NativeArray<int>(source.GetSubMesh(part).indexCount, Unity.Collections.Allocator.Temp);
                source.GetIndices(corners, part);
                // Mirroring turns the triangles inside out, so their corners change places.
                var turned = Enumerable.Range(0, corners.Length).Select(i => corners[i / 3 * 3 + (2 - i % 3)]).SelectMany(BitConverter.GetBytes).ToArray();
                var primitive = new JObject { ["attributes"] = attributes.DeepClone(), ["indices"] = AddAccessor(turned, IndexType, "SCALAR", corners.Length) };
                if (part < surfaces.Length && surfaces[part] != null) primitive["material"] = AddMaterial(surfaces[part]);
                primitives.Add(primitive);
            }
            meshes.Add(new JObject { ["name"] = mesh.name, ["primitives"] = primitives });
            return meshes.Count - 1;
        }

        int AddNumbers(IEnumerable<float> numbers, string type, int count) => AddAccessor(numbers.SelectMany(BitConverter.GetBytes).ToArray(), FloatType, type, count);

        int AddAccessor(byte[] bytes, int component, string type, int count)
        {
            accessors.Add(new JObject { ["bufferView"] = AddView(bytes), ["componentType"] = component, ["type"] = type, ["count"] = count });
            return accessors.Count - 1;
        }

        int AddView(byte[] bytes)
        {
            while (data.Length % 4 != 0) data.WriteByte(0);
            views.Add(new JObject { ["buffer"] = 0, ["byteOffset"] = data.Length, ["byteLength"] = bytes.Length });
            data.Write(bytes, 0, bytes.Length);
            return views.Count - 1;
        }

        // ---------------------------------------------------------------- materials

        /// <summary>The name of a material matters: the game finds its own material by it.</summary>
        int AddMaterial(Material source)
        {
            if (materialIndices.TryGetValue(source, out var known)) return known;
            var color = (source.HasColor("_BaseColor") ? source.GetColor("_BaseColor") : Color.white).linear;
            var look = new JObject { ["baseColorFactor"] = new JArray(color.r, color.g, color.b, color.a), ["metallicFactor"] = 0, ["roughnessFactor"] = .9f };
            if (source.mainTexture != null && AddTexture(source.mainTexture) is >= 0 and var texture)
            {
                var map = new JObject { ["index"] = texture };
                if (source.mainTextureOffset != Vector2.zero)
                {
                    transforms = true;
                    map["extensions"] = new JObject { ["KHR_texture_transform"] = new JObject { ["offset"] = new JArray(source.mainTextureOffset.x, -source.mainTextureOffset.y) } };
                }
                look["baseColorTexture"] = map;
            }
            var material = new JObject { ["name"] = source.name, ["pbrMetallicRoughness"] = look };
            if (source.HasFloat("_Cull") && source.GetFloat("_Cull") == 0) material["doubleSided"] = true;
            if (source.HasFloat("_AlphaClip") && source.GetFloat("_AlphaClip") > 0) material["alphaMode"] = "MASK";
            else if (source.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent) material["alphaMode"] = "BLEND";
            materials.Add(material);
            return materialIndices[source] = materials.Count - 1;
        }

        int AddTexture(Texture texture)
        {
            if (textureIndices.TryGetValue(texture, out var known)) return known;
            var path = AssetDatabase.GetAssetPath(texture);
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return -1;
            images.Add(new JObject { ["name"] = texture.name, ["mimeType"] = "image/png", ["bufferView"] = AddView(File.ReadAllBytes(path)) });
            textures.Add(new JObject { ["source"] = images.Count - 1 });
            return textureIndices[texture] = textures.Count - 1;
        }
    }
}
