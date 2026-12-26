using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Maps
{
    /// <summary>One map found on this computer.</summary>
    public sealed class MapInfo
    {
        Texture2D picture;
        bool pictureLoaded;

        /// <summary>Name that no other map on this computer has.</summary>
        public string Key { get; }
        public string File { get; }
        /// <summary>Name of the mod that brings the map, or empty for a map of the player.</summary>
        public string Origin { get; }
        /// <summary>The game can write the file. Maps inside a packed mod can only be copied.</summary>
        public bool CanChange { get; }
        /// <summary>Content of the map. Empty when the file has a problem.</summary>
        public MapData Data { get; }
        /// <summary>Why the map cannot be used, or null.</summary>
        public ContentException Problem { get; }

        public string Name => Data.name;
        public bool IsPlayable => Problem == null && Data.IsPlayable;

        internal MapInfo(MapShelf shelf, string file)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            (Key, File, Origin, CanChange) = (shelf.owner.Length > 0 ? $"{shelf.owner}/{name}" : name, file, shelf.title, shelf.canChange);
            try
            {
                Data = MapFile.Read(JsonValues.ReadFile(file, Path.GetFileName(file)), Path.GetFileName(file), GameContent.Active.Pieces, shelf.owner);
            }
            catch (ContentException problem)
            {
                Problem = problem;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Problem = new ContentException("file.error.read", error.Message);
            }
            Data ??= new MapData { name = name };
        }

        /// <summary>Picture beside the map with the same name, or null.</summary>
        public Texture2D Picture
        {
            get
            {
                if (pictureLoaded) return picture;
                pictureLoaded = true;
                var file = PictureOf(File);
                try
                {
                    if (System.IO.File.Exists(file)) picture = PictureFile.Decode(System.IO.File.ReadAllBytes(file), Path.GetFileName(file));
                }
                catch (Exception error) when (error is ContentException or IOException or UnauthorizedAccessException)
                {
                    // The map is listed without a picture.
                }
                return picture;
            }
        }

        /// <summary>Identifiers of the mods whose pieces a map uses.</summary>
        public static IEnumerable<string> ModsOf(MapData map) =>
            map.objects.Where(entry => entry.kind == MapObjectKind.Piece && entry.piece.Contains('.')).Select(entry => entry.piece.Split('.')[0]).Distinct();

        /// <summary>Path of the picture that belongs to a map.</summary>
        public static string PictureOf(string file) => Path.ChangeExtension(file, ".png");

        internal void Release()
        {
            if (picture != null) Core.AssetCleaner.Remove(picture);
            picture = null;
        }
    }
}
