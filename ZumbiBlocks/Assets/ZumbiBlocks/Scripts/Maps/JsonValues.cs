using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ZumbiBlocks.Maps
{
    /// <summary>
    /// Reads values of JSON files that were written by hand or came from another computer. A wrong value is reported with the
    /// file, the line and the reason.
    /// </summary>
    public static class JsonValues
    {
        const double LargestNumber = 1e9;

        /// <param name="name">Name of the file in messages.</param>
        public static JObject Read(TextReader source, string name)
        {
            using var text = new JsonTextReader(source) { MaxDepth = 32, DateParseHandling = DateParseHandling.None };
            try
            {
                return JObject.Load(text, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            }
            catch (JsonException)
            {
                throw ContentException.In($"{name} ({Math.Max(1, text.LineNumber)})", "file.error.json");
            }
        }

        public static JObject ReadFile(string path, string name)
        {
            if (!File.Exists(path)) throw ContentException.In(name, "file.error.missing");
            using var file = new StreamReader(path);
            return Read(file, name);
        }

        /// <summary>Refuses names that mean nothing, which are usually typing mistakes.</summary>
        public static void CheckNames(JObject source, IEnumerable<string> known, string file)
        {
            foreach (var value in source.Properties())
            {
                if (known.Contains(value.Name)) continue;
                var closest = Closest(value.Name, known);
                throw closest.Length > 0
                    ? ContentException.At(file, value, "file.error.similar", value.Name, closest)
                    : ContentException.At(file, value, "file.error.name", value.Name);
            }
        }

        /// <summary>A text, or an empty one when there is no value.</summary>
        public static string Text(JToken value, string name, string file) =>
            value is null ? "" : value.Type == JTokenType.String ? (string)value : throw ContentException.At(file, value, "file.error.text", name);

        public static bool Switch(JToken value, string name, string file) =>
            value.Type == JTokenType.Boolean ? (bool)value : throw ContentException.At(file, value, "file.error.bool", name);

        public static float Number(JToken value, string name, string file, bool whole = false)
        {
            if (value.Type != JTokenType.Integer && (whole || value.Type != JTokenType.Float)) throw ContentException.At(file, value, whole ? "file.error.whole" : "file.error.number", name);
            var number = value.Value<double>();
            return Math.Abs(number) <= LargestNumber ? (float)number : throw ContentException.At(file, value, "file.error.number", name);
        }

        public static float Number(JToken value, string name, string file, float least, float most, bool whole = false)
        {
            var number = Number(value, name, file, whole);
            return number >= least && number <= most ? number : throw ContentException.At(file, value, "file.error.range", name, least, most);
        }

        public static T Choice<T>(JToken value, string name, string file, IEnumerable<T> choices) where T : struct, Enum
        {
            if (value.Type == JTokenType.String && Enum.TryParse<T>((string)value, true, out var choice) && choices.Contains(choice)) return choice;
            throw ContentException.At(file, value, "file.error.choice", name, string.Join(", ", choices));
        }

        public static Color Color(JToken value, string name, string file)
        {
            if (value.Type == JTokenType.String && ((string)value).StartsWith("#") && ColorUtility.TryParseHtmlString((string)value, out var color)) return color;
            throw ContentException.At(file, value, "file.error.color", name);
        }

        public static Vector3 Vector(JToken value, string name, string file)
        {
            if (value is not JArray { Count: 3 } list) throw ContentException.At(file, value, "file.error.list", name, 3);
            return new Vector3(Number(list[0], name, file), Number(list[1], name, file), Number(list[2], name, file));
        }

        /// <summary>The known name that looks most like a wrong one, or an empty text when none is close.</summary>
        public static string Closest(string wrong, IEnumerable<string> names)
        {
            var best = "";
            var least = Mathf.Max(2, wrong.Length / 3) + 1;
            foreach (var name in names)
            {
                var distance = Distance(wrong.ToLowerInvariant(), name.ToLowerInvariant());
                if (distance >= least) continue;
                least = distance;
                best = name;
            }
            return best;
        }

        /// <summary>Number of letters that have to be added, removed or changed to turn one word into the other.</summary>
        static int Distance(string from, string to)
        {
            var row = Enumerable.Range(0, to.Length + 1).ToArray();
            for (var i = 1; i <= from.Length; i++)
            {
                var corner = row[0];
                row[0] = i;
                for (var j = 1; j <= to.Length; j++)
                {
                    var above = row[j];
                    row[j] = Math.Min(Math.Min(row[j], row[j - 1]) + 1, corner + (from[i - 1] == to[j - 1] ? 0 : 1));
                    corner = above;
                }
            }
            return row[^1];
        }
    }
}
