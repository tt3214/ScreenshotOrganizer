using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScreenshotOrganizer.Core
{
    public static class Locations
    {
        /// <summary>The usual places screenshots end up. Folders that do not exist are left out.</summary>
        public static List<ScanLocation> Defaults(string screenshotsFolder, string desktop, string downloads, string captures)
        {
            var all = new List<ScanLocation>
            {
                new ScanLocation { Label = "Pictures\\Screenshots", Path = screenshotsFolder, Recursive = true },
                new ScanLocation { Label = "Desktop", Path = desktop, Recursive = false },
                new ScanLocation { Label = "Downloads", Path = downloads, Recursive = false },
                new ScanLocation { Label = "Videos\\Captures", Path = captures, Recursive = false },
            };
            return all.Where(l => !string.IsNullOrEmpty(l.Path) && Directory.Exists(l.Path)).ToList();
        }

        public static ScanLocation Custom(string folder) =>
            new ScanLocation { Label = "Added: " + (Path.GetFileName(folder.TrimEnd('\\')) is string n && n.Length > 0 ? n : folder), Path = Path.GetFullPath(folder).TrimEnd('\\'), Recursive = false };
    }
}
