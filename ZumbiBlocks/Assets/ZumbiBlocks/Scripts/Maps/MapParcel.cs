using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Maps
{
    /// <summary>
    /// A map as it travels to the players who join. It only holds the list of objects, and everything in it is checked as if
    /// it was a file from a stranger.
    /// </summary>
    public static class MapParcel
    {
        /// <summary>Most bytes that are accepted, before and after they are extracted.</summary>
        public const int LargestParcel = 1024 * 1024, LargestMap = 8 * 1024 * 1024;

        public static byte[] Pack(MapData map)
        {
            var text = Encoding.UTF8.GetBytes(MapFile.Write(map));
            using var result = new MemoryStream();
            using (var zip = new DeflateStream(result, CompressionLevel.Optimal, true)) zip.Write(text, 0, text.Length);
            return result.ToArray();
        }

        /// <summary>Reads a map that came from another computer. Returns null when it is not valid.</summary>
        public static MapData Unpack(byte[] parcel, MapPieceCatalog pieces)
        {
            if (parcel == null || parcel.Length == 0 || parcel.Length > LargestParcel) return null;
            try
            {
                using var zip = new DeflateStream(new MemoryStream(parcel), CompressionMode.Decompress);
                using var text = new MemoryStream();
                var buffer = new byte[81920];
                for (int read; (read = zip.Read(buffer, 0, buffer.Length)) > 0;)
                {
                    // A small parcel can hold a text that fills the memory.
                    if (text.Length + read > LargestMap) return null;
                    text.Write(buffer, 0, read);
                }
                text.Position = 0;
                return MapFile.Read(JsonValues.Read(new StreamReader(text, Encoding.UTF8), "Map"), "Map", pieces, "");
            }
            catch (Exception error) when (error is ContentException or InvalidDataException or IOException or JsonException)
            {
                return null;
            }
        }
    }
}
