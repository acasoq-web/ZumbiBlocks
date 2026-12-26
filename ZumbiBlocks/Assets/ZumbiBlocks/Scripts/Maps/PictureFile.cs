using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Maps
{
    /// <summary>Makes textures from PNG and JPEG files.</summary>
    public static class PictureFile
    {
        /// <summary>Longest side of a picture, in pixels.</summary>
        const int LargestSide = 4096;

        /// <param name="name">Name of the file in messages.</param>
        /// <param name="crisp">Pixels keep hard edges, like in the pictures of the models of the game.</param>
        public static Texture2D Decode(byte[] bytes, string name, bool crisp = false)
        {
            // The size is checked first, because a small file can hold a picture that fills the memory.
            if (!PictureSize.TryRead(bytes, out var width, out var height)) throw ContentException.In(name, "file.error.picture");
            if (width > LargestSide || height > LargestSide) throw ContentException.In(name, "file.error.picturesize", LargestSide);
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = crisp ? FilterMode.Point : FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            if (!picture.LoadImage(bytes, false))
            {
                AssetCleaner.Remove(picture);
                throw ContentException.In(name, "file.error.picture");
            }
            // Block compression only fits sides that are multiples of four.
            if (!crisp && width % 4 == 0 && height % 4 == 0) picture.Compress(true);
            picture.Apply(false, true);
            picture.name = System.IO.Path.GetFileNameWithoutExtension(name);
            return picture;
        }
    }
}
