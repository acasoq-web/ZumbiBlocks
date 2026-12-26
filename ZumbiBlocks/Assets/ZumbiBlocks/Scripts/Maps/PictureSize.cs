namespace ZumbiBlocks.Maps
{
    /// <summary>Reads the size of a PNG or JPEG picture from its first bytes, without decoding it.</summary>
    static class PictureSize
    {
        public static bool TryRead(byte[] bytes, out int width, out int height)
        {
            (width, height) = (0, 0);
            if (bytes.Length < 26) return false;
            if (bytes[0] == 0x89 && bytes[1] == 'P' && bytes[2] == 'N' && bytes[3] == 'G')
            {
                width = Number(bytes, 16) << 16 | Number(bytes, 18);
                height = Number(bytes, 20) << 16 | Number(bytes, 22);
            }
            else if (bytes[0] == 0xFF && bytes[1] == 0xD8) ReadJpeg(bytes, out width, out height);
            return width > 0 && height > 0;
        }

        static int Number(byte[] bytes, int start) => bytes[start] << 8 | bytes[start + 1];

        /// <summary>A JPEG file is a chain of segments. One of the frame segments holds the size.</summary>
        static void ReadJpeg(byte[] bytes, out int width, out int height)
        {
            (width, height) = (0, 0);
            for (var i = 2; i + 9 < bytes.Length && bytes[i] == 0xFF;)
            {
                var kind = bytes[i + 1];
                if (kind == 0xFF)
                {
                    i++;
                    continue;
                }
                if (kind is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
                {
                    height = Number(bytes, i + 5);
                    width = Number(bytes, i + 7);
                    return;
                }
                i += 2 + Number(bytes, i + 2);
            }
        }
    }
}
