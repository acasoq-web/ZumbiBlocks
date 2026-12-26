using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Maps
{
    /// <summary>
    /// Reads and writes maps as text. Every object has one line, so a map can also be changed with a text editor and two
    /// versions of it can be compared.
    /// </summary>
    public static class MapFile
    {
        public const int CurrentFormat = 1;
        public const int LongestName = 40, LongestDescription = 300;
        public const float LongestRange = 100, StrongestLight = 20, NarrowestCone = 2, WidestCone = 175;

        const string At = "at", Turn = "turn", Size = "size", Paint = "paint", Color = "color", Surface = "surface",
            Range = "range", Strength = "strength", NightOnly = "nightOnly", Cone = "cone", Softness = "softness", Effect = "effect";

        static readonly string[] names = { "format", "name", "description", "hour", "hourStays", "objects" };

        /// <summary>Values that each kind of object can have, besides the one that names the kind.</summary>
        static readonly Dictionary<string, (MapObjectKind kind, string[] values)> kinds = new()
        {
            ["piece"] = (MapObjectKind.Piece, new[] { At, Turn, Size, Paint }),
            ["block"] = (MapObjectKind.Block, new[] { At, Turn, Size, Color, Surface }),
            ["light"] = (MapObjectKind.Light, new[] { At, Turn, Cone, Softness, Range, Strength, Effect, NightOnly }),
            ["area"] = (MapObjectKind.Area, new[] { At, Turn, Size })
        };

        static readonly SurfaceKind[] surfaces = { SurfaceKind.Default, SurfaceKind.Metal, SurfaceKind.Wood };

        // ---------------------------------------------------------------- reading

        /// <summary>Reads the map of the game.</summary>
        public static MapData ReadCity() => Read(JObject.Parse(GameContent.Original.CityMap.text), "City", GameContent.Original.Pieces, "");

        /// <param name="mod">Identifier of the mod that has the map. Its own pieces can be named without it.</param>
        internal static MapData Read(JObject source, string file, MapPieceCatalog pieces, string mod)
        {
            JsonValues.CheckNames(source, names, file);
            if (source["format"] is { } format && (format.Type != JTokenType.Integer || (long)format is < 1 or > CurrentFormat))
                throw ContentException.At(file, format, "file.error.format");
            var map = new MapData
            {
                name = Texts.Clean(JsonValues.Text(source["name"], "name", file), LongestName, Path.GetFileNameWithoutExtension(file)),
                description = Texts.Clean(JsonValues.Text(source["description"], "description", file), LongestDescription)
            };
            if (source["hour"] is { } hour) map.hour = JsonValues.Number(hour, "hour", file, 0, 24);
            if (source["hourStays"] is { } stays) map.hourStays = JsonValues.Switch(stays, "hourStays", file);
            if (source["objects"] is null) return map;
            if (source["objects"] is not JArray list) throw ContentException.At(file, source["objects"], "file.error.value", "objects");
            if (list.Count > MapData.MostObjects) throw ContentException.At(file, list, "maps.error.many", MapData.MostObjects);
            foreach (var entry in list)
                map.objects.Add(entry is JObject content ? ReadObject(content, file, pieces, mod) : throw ContentException.At(file, entry, "file.error.value", "objects"));
            return map;
        }

        static MapObject ReadObject(JObject source, string file, MapPieceCatalog pieces, string mod)
        {
            var name = source.Properties().Select(value => value.Name).FirstOrDefault(kinds.ContainsKey) ?? throw ContentException.At(file, source, "maps.error.kind", string.Join(", ", kinds.Keys));
            var (kind, values) = kinds[name];
            JsonValues.CheckNames(source, values.Append(name), file);
            var result = new MapObject { kind = kind };
            var type = source[name];
            switch (kind)
            {
                case MapObjectKind.Piece:
                    var key = JsonValues.Text(type, name, file);
                    var piece = pieces.Find(key) ?? pieces.Find(mod + "." + key) ?? throw UnknownPiece(file, type, key, pieces);
                    result.piece = piece.Key;
                    if (source[Paint] is { } paint) result.paint = (int)JsonValues.Number(paint, Paint, file, 0, pieces.Paints.Count - 1, true);
                    break;
                case MapObjectKind.Block:
                    result.shape = JsonValues.Choice(type, name, file, (BlockShape[])Enum.GetValues(typeof(BlockShape)));
                    if (source[Color] is { } color) result.color = JsonValues.Color(color, Color, file);
                    if (source[Surface] is { } surface) result.surface = JsonValues.Choice(surface, Surface, file, surfaces);
                    break;
                case MapObjectKind.Light:
                    result.color = JsonValues.Color(type, name, file);
                    if (source[Range] is { } range) result.range = JsonValues.Number(range, Range, file, .1f, LongestRange);
                    if (source[Strength] is { } strength) result.strength = JsonValues.Number(strength, Strength, file, 0, StrongestLight);
                    if (source[NightOnly] is { } night) result.nightOnly = JsonValues.Switch(night, NightOnly, file);
                    if (source[Effect] is { } effect) result.effect = JsonValues.Choice(effect, Effect, file, (LampEffect[])Enum.GetValues(typeof(LampEffect)));
                    if (source[Cone] is not { } cone) break;
                    result.light = LampShape.Cone;
                    result.cone = JsonValues.Number(cone, Cone, file, NarrowestCone, WidestCone);
                    if (source[Softness] is { } softness) result.softness = JsonValues.Number(softness, Softness, file, 0, 1);
                    break;
                case MapObjectKind.Area:
                    result.area = JsonValues.Choice(type, name, file, (AreaKind[])Enum.GetValues(typeof(AreaKind)));
                    break;
            }
            result.color.a = 1;
            result.position = JsonValues.Vector(source[At] ?? throw ContentException.At(file, source, "maps.error.place"), At, file);
            if (!MapData.IsInside(result.position)) throw ContentException.At(file, source[At], "maps.error.far", MapData.Reach, MapData.Lowest, MapData.Highest);
            if (source[Turn] is { } turn)
                result.rotation = turn is JArray ? JsonValues.Vector(turn, Turn, file) : new Vector3(0, JsonValues.Number(turn, Turn, file, -360, 360), 0);
            if (source[Size] is { } size) result.size = ReadSize(size, file);
            return result;
        }

        static Vector3 ReadSize(JToken value, string file)
        {
            var size = value is JArray ? JsonValues.Vector(value, Size, file) : Vector3.one * JsonValues.Number(value, Size, file);
            for (var i = 0; i < 3; i++)
                if (size[i] < MapData.Smallest || size[i] > MapData.Largest) throw ContentException.At(file, value, "file.error.range", Size, MapData.Smallest, MapData.Largest);
            return size;
        }

        static ContentException UnknownPiece(string file, JToken value, string key, MapPieceCatalog pieces)
        {
            var closest = JsonValues.Closest(key, pieces.Pieces.Select(piece => piece.Key));
            return closest.Length > 0 ? ContentException.At(file, value, "file.error.similar", key, closest) : ContentException.At(file, value, "maps.error.piece", key);
        }

        /// <summary>What blocks and pieces of mods can be made of.</summary>
        public static IReadOnlyList<SurfaceKind> Surfaces => surfaces;

        // ---------------------------------------------------------------- writing

        /// <summary>Text of a map. Values that are not set are left out.</summary>
        public static string Write(MapData map)
        {
            var text = new StringBuilder("{\n");
            void Line(string name, object value) => text.Append($"  \"{name}\": {JsonConvert.SerializeObject(value)},\n");
            Line("format", CurrentFormat);
            Line("name", map.name);
            if (map.description.Length > 0) Line("description", map.description);
            if (map.hour >= 0) Line("hour", Round(map.hour));
            if (map.hourStays) Line("hourStays", true);
            text.Append("  \"objects\": [");
            text.Append(string.Join(",", map.objects.Select(entry => "\n    { " + string.Join(", ", Describe(entry).Select(value => $"\"{value.name}\": {value.text}")) + " }")));
            return text.Append(map.objects.Count > 0 ? "\n  ]\n}\n" : "]\n}\n").ToString();
        }

        static IEnumerable<(string name, string text)> Describe(MapObject source)
        {
            string Quote(object value) => JsonConvert.ToString(value.ToString());
            yield return source.kind switch
            {
                MapObjectKind.Piece => ("piece", Quote(source.piece)),
                MapObjectKind.Block => ("block", Quote(source.shape)),
                MapObjectKind.Light => ("light", Quote(Hex(source.color))),
                _ => ("area", Quote(source.area))
            };
            yield return (At, List(source.position));
            if (source.HasDirection)
            {
                var (x, y, z) = (Angle(source.rotation.x), Angle(source.rotation.y), Angle(source.rotation.z));
                if (x != 0 || z != 0) yield return (Turn, $"[{Plain(x)}, {Plain(y)}, {Plain(z)}]");
                else if (y != 0) yield return (Turn, Plain(y));
            }
            if (source.kind == MapObjectKind.Light)
            {
                if (source.light == LampShape.Cone)
                {
                    yield return (Cone, Plain(Round(source.cone)));
                    yield return (Softness, Plain(Round(source.softness)));
                }
                yield return (Range, Plain(Round(source.range)));
                yield return (Strength, Plain(Round(source.strength)));
                if (source.effect != LampEffect.Steady) yield return (Effect, Quote(source.effect));
                if (source.nightOnly) yield return (NightOnly, "true");
                yield break;
            }
            var even = source.size.x == source.size.y && source.size.y == source.size.z;
            if (!even) yield return (Size, List(source.size));
            else if (source.size.x != 1) yield return (Size, Plain(Round(source.size.x)));
            if (source.kind == MapObjectKind.Piece && source.paint != 0) yield return (Paint, source.paint.ToString(CultureInfo.InvariantCulture));
            if (source.kind != MapObjectKind.Block) yield break;
            yield return (Color, Quote(Hex(source.color)));
            if (source.surface != SurfaceKind.Default) yield return (Surface, Quote(source.surface));
        }

        public static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color).ToLowerInvariant();

        static double Round(float value) => Math.Round(value, 3);

        static double Angle(float degrees)
        {
            var turn = Math.Round(Mathf.Repeat(degrees, 360), 3);
            return turn >= 360 ? 0 : turn;
        }

        static string Plain(double value) => value.ToString(CultureInfo.InvariantCulture);
        static string List(Vector3 value) => $"[{Plain(Round(value.x))}, {Plain(Round(value.y))}, {Plain(Round(value.z))}]";
    }
}
