using System;
using System.IO;
using System.Linq;

namespace ScreenshotOrganizer.Core
{
    public static class NamePatterns
    {
        public static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" };
        private static readonly string[] Prefixes = { "Screenshot", "Screen Shot", "Snip", "Capture", "Annotation" };

        public static bool IsImage(string path)
        {
            var ext = Path.GetExtension(path ?? "");
            return ImageExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>True for image files named like Screenshot*, Screenshot (n), Screen Shot*, Snip*, Capture* or Annotation*.</summary>
        public static bool LooksLikeScreenshot(string pathOrName)
        {
            if (!IsImage(pathOrName)) return false;
            var stem = Path.GetFileNameWithoutExtension(pathOrName ?? "").TrimStart();
            return Prefixes.Any(p => stem.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        }
    }
}
