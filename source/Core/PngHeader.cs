using System;
using System.IO;

namespace ScreenshotOrganizer.Core
{
    /// <summary>Reads the pixel size of a PNG from its first 24 bytes only; the image data is never loaded.</summary>
    public static class PngHeader
    {
        private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        public static bool TryParse(byte[] b, int count, out int width, out int height)
        {
            width = height = 0;
            if (b == null || count < 24) return false;
            for (var i = 0; i < 8; i++) if (b[i] != Signature[i]) return false;
            if (b[12] != (byte)'I' || b[13] != (byte)'H' || b[14] != (byte)'D' || b[15] != (byte)'R') return false;
            var w = ReadInt(b, 16);
            var h = ReadInt(b, 20);
            if (w <= 0 || h <= 0 || w > 1000000 || h > 1000000) return false;
            width = w; height = h;
            return true;
        }

        private static int ReadInt(byte[] b, int o) => (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];

        public static bool TryReadSize(string path, out int width, out int height)
        {
            width = height = 0;
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var buf = new byte[24];
                    var n = 0;
                    while (n < 24) { var r = fs.Read(buf, n, 24 - n); if (r <= 0) break; n += r; }
                    return TryParse(buf, n, out width, out height);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; }
        }
    }
}
