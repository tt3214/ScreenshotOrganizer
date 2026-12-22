using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ScreenshotOrganizer.Core
{
    /// <summary>Works out what Organize and Rename would do, without touching any file.</summary>
    public static class Planner
    {
        public static bool SamePath(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

        /// <summary>First free name: "name.png", then "name (2).png", "name (3).png"...</summary>
        public static string UniquePath(string dir, string fileName, Func<string, bool> exists, ISet<string> reserved)
        {
            var stem = Path.GetFileNameWithoutExtension(fileName);
            var ext = Path.GetExtension(fileName);
            var p = Path.Combine(dir, fileName);
            var n = 2;
            while (exists(p) || (reserved != null && reserved.Contains(p))) { p = Path.Combine(dir, stem + " (" + n + ")" + ext); n++; }
            return p;
        }

        public static string OrganizedFolder(string root, DateTime taken) =>
            Path.Combine(root, taken.Year.ToString("0000", CultureInfo.InvariantCulture), taken.Month.ToString("00", CultureInfo.InvariantCulture));

        public static string RenamedName(DateTime taken, string extension) =>
            "Screenshot " + taken.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture) + (extension ?? "").ToLowerInvariant();

        /// <summary>True when the name is already the date name, or the date name with a " (n)" clash suffix.</summary>
        private static bool IsDateName(string name, string wanted)
        {
            if (string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase)) return true;
            var ext = Path.GetExtension(wanted);
            var stem = Path.GetFileNameWithoutExtension(wanted);
            return System.Text.RegularExpressions.Regex.IsMatch(name, "^" + System.Text.RegularExpressions.Regex.Escape(stem) + @" \(\d+\)" + System.Text.RegularExpressions.Regex.Escape(ext) + "$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        public static List<PlannedMove> PlanOrganize(IEnumerable<ShotFile> files, string root, Func<string, bool> exists)
        {
            var plan = new List<PlannedMove>();
            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files.OrderBy(x => x.Modified))
            {
                var dir = OrganizedFolder(root, f.Modified);
                if (SamePath(Path.GetDirectoryName(f.FullPath), dir)) continue;
                var to = UniquePath(dir, f.Name, exists, reserved);
                reserved.Add(to);
                plan.Add(new PlannedMove { From = f.FullPath, To = to });
            }
            return plan;
        }

        public static List<PlannedMove> PlanRename(IEnumerable<ShotFile> files, Func<string, bool> exists)
        {
            var plan = new List<PlannedMove>();
            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files.OrderBy(x => x.Modified))
            {
                var dir = Path.GetDirectoryName(f.FullPath);
                var wanted = RenamedName(f.Modified, Path.GetExtension(f.FullPath));
                if (IsDateName(f.Name, wanted)) continue;
                var to = UniquePath(dir, wanted, exists, reserved);
                if (string.Equals(to, f.FullPath, StringComparison.OrdinalIgnoreCase)) continue;
                reserved.Add(to);
                plan.Add(new PlannedMove { From = f.FullPath, To = to });
            }
            return plan;
        }
    }
}
