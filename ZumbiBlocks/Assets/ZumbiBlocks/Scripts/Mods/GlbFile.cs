using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// The containers of a binary glTF file: its description, its block of numbers and its pictures. Everything has to be
    /// inside the file, links to other files are refused.
    /// </summary>
    sealed class GlbFile
    {
        const uint Magic = 0x46546C67, JsonChunk = 0x4E4F534A, BinaryChunk = 0x004E4942;
        /// <summary>Most values in one list. Far more than a model of the game needs.</summary>
        const int LongestList = 1_000_000;

        readonly byte[] data = Array.Empty<byte>();
        readonly Func<byte[], Texture2D> decode;
        readonly Dictionary<int, Texture2D> pictures = new();

        public string Path { get; }
        public JObject Json { get; }

        public GlbFile(string path, byte[] bytes, Func<byte[], Texture2D> decode)
        {
            Path = path;
            this.decode = decode;
            if (!path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) || bytes.Length < 20 || BitConverter.ToUInt32(bytes, 0) != Magic || BitConverter.ToUInt32(bytes, 4) != 2)
                throw Fail("file.error.glb");
            for (long start = 12; start + 8 <= bytes.Length;)
            {
                var length = BitConverter.ToUInt32(bytes, (int)start);
                var kind = BitConverter.ToUInt32(bytes, (int)start + 4);
                if (start + 8 + length > bytes.Length) throw Fail("file.error.glb");
                if (kind == JsonChunk) Json = Parse(Encoding.UTF8.GetString(bytes, (int)start + 8, (int)length));
                else if (kind == BinaryChunk) data = bytes.AsSpan((int)start + 8, (int)length).ToArray();
                start += 8 + length;
            }
            if (Json == null) throw Fail("file.error.glb");
            if (Json["extensionsRequired"] is JArray { Count: > 0 } required) throw Fail("file.error.glbextension", string.Join(", ", required.Select(name => (string)name)));
        }

        public ContentException Fail(string key, params object[] arguments) => ContentException.In(Path, key, arguments);

        JObject Parse(string text)
        {
            try
            {
                using var reader = new JsonTextReader(new StringReader(text)) { MaxDepth = 32 };
                return JObject.Load(reader);
            }
            catch (JsonException)
            {
                throw Fail("file.error.glb");
            }
        }

        /// <summary>Entry of one of the lists of the file.</summary>
        public JObject Entry(string list, int index) =>
            Json[list] is JArray entries && index >= 0 && index < entries.Count && entries[index] is JObject entry ? entry : throw Fail("file.error.glb");

        (int start, int length, int stride) View(int index)
        {
            var view = Entry("bufferViews", index);
            long start = (long?)view["byteOffset"] ?? 0, length = (long?)view["byteLength"] ?? 0;
            if (start < 0 || length < 0 || start + length > data.Length) throw Fail("file.error.glb");
            return ((int)start, (int)length, (int?)view["byteStride"] ?? 0);
        }

        /// <summary>Reads a list of numbers. Whole numbers that stand for fractions are converted.</summary>
        public float[] Numbers(int index, int width, out int count)
        {
            var accessor = Entry("accessors", index);
            var type = (int?)accessor["componentType"] ?? 0;
            var parts = (string)accessor["type"] switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, _ => 0 };
            var size = type switch { 5120 or 5121 => 1, 5122 or 5123 => 2, 5125 or 5126 => 4, _ => 0 };
            count = (int)Math.Min((long?)accessor["count"] ?? 0, int.MaxValue);
            if (parts != width || size == 0 || count is < 0 or > LongestList || accessor["sparse"] != null || accessor["bufferView"] == null) throw Fail("file.error.glb");
            var (start, length, stride) = View((int)accessor["bufferView"]);
            var offset = (long?)accessor["byteOffset"] ?? 0;
            if (stride == 0) stride = size * parts;
            if (offset < 0 || stride < size * parts || count > 0 && offset + (long)stride * (count - 1) + size * parts > length) throw Fail("file.error.glb");
            var scale = (bool?)accessor["normalized"] == true ? type switch { 5120 => 127f, 5121 => 255f, 5122 => 32767f, 5123 => 65535f, _ => 1f } : 1;
            var numbers = new float[count * parts];
            for (var i = 0; i < count; i++)
                for (var part = 0; part < parts; part++)
                {
                    var at = start + (int)offset + stride * i + size * part;
                    var number = type switch
                    {
                        5120 => (sbyte)data[at],
                        5121 => data[at],
                        5122 => BitConverter.ToInt16(data, at),
                        5123 => BitConverter.ToUInt16(data, at),
                        5125 => BitConverter.ToUInt32(data, at),
                        _ => BitConverter.ToSingle(data, at)
                    } / scale;
                    if (float.IsNaN(number) || float.IsInfinity(number)) throw Fail("file.error.glb");
                    numbers[i * parts + part] = number;
                }
            return numbers;
        }

        public Texture2D Picture(int texture)
        {
            var image = (int?)Entry("textures", texture)["source"] ?? -1;
            if (pictures.TryGetValue(image, out var known)) return known;
            var entry = Entry("images", image);
            if (entry["bufferView"] == null) throw Fail("file.error.glblink");
            var (start, length, _) = View((int)entry["bufferView"]);
            return pictures[image] = decode(data.AsSpan(start, length).ToArray());
        }
    }
}
