using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace ScreenshotOrganizer.Core
{
    public static class Scanner
    {
        /// <summary>
        /// Finds screenshots in the given folders. Image files only, hidden/system files and links are skipped.
        /// A file counts when its name matches a screenshot pattern, or it is a PNG whose pixel size equals a screen size.
        /// </summary>
        public static ScanResult Scan(IEnumerable<ScanLocation> locations, ICollection<string> screenSizes, CancellationToken token, Action<string> progress = null)
        {
            var result = new ScanResult();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var loc in locations)
            {
                token.ThrowIfCancellationRequested();
                if (!Directory.Exists(loc.Path)) { result.FoldersMissing++; continue; }
                progress?.Invoke(loc.Label);
                var stack = new Stack<string>();
                stack.Push(loc.Path);
                while (stack.Count > 0)
                {
                    var dir = stack.Pop();
                    token.ThrowIfCancellationRequested();
                    IEnumerable<string> files;
                    try { files = Directory.EnumerateFiles(dir).ToList(); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { result.Unreadable++; continue; }
                    foreach (var f in files)
                    {
                        token.ThrowIfCancellationRequested();
                        if (!NamePatterns.IsImage(f)) continue;
                        try
                        {
                            var info = new FileInfo(f);
                            if ((info.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue;
                            var full = info.FullName;
                            if (seen.Contains(full)) continue;
                            int w = 0, h = 0;
                            var isPng = string.Equals(info.Extension, ".png", StringComparison.OrdinalIgnoreCase);
                            if (isPng) PngHeader.TryReadSize(full, out w, out h);
                            var byName = NamePatterns.LooksLikeScreenshot(full);
                            var bySize = isPng && w > 0 && screenSizes != null && screenSizes.Contains(w + "x" + h);
                            if (!byName && !bySize) continue;
                            seen.Add(full);
                            result.Files.Add(new ShotFile { FullPath = full, Size = info.Length, Modified = info.LastWriteTime, Width = w, Height = h, Location = loc.Label });
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { result.Unreadable++; }
                    }
                    if (!loc.Recursive) continue;
                    try
                    {
                        foreach (var d in Directory.EnumerateDirectories(dir))
                        {
                            var attrs = File.GetAttributes(d);
                            if ((attrs & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                            stack.Push(d);
                        }
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { result.Unreadable++; }
                }
            }
            result.Files.Sort((a, b) => b.Modified.CompareTo(a.Modified));
            return result;
        }

        public static string SizeKey(int w, int h) => w + "x" + h;
    }
}
