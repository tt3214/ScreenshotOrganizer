using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScreenshotOrganizer.Core
{
    /// <summary>Moves and renames files one by one. Never overwrites, never touches non-image files or files outside the chosen folders.</summary>
    public static class Mover
    {
        public static bool IsInside(string path, IEnumerable<string> roots)
        {
            string full;
            try { full = Path.GetFullPath(path); } catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) { return false; }
            return roots.Any(r =>
            {
                var root = Path.GetFullPath(r).TrimEnd('\\');
                return full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase);
            });
        }

        /// <summary>True when another program has the file open so it cannot be moved safely.</summary>
        public static bool IsInUse(string path)
        {
            try { using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) { } return false; }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        public static MoveBatch Apply(BatchKind kind, IEnumerable<PlannedMove> plan, IEnumerable<string> allowedRoots, Action<string, string> move = null)
        {
            move = move ?? File.Move;
            var roots = allowedRoots.ToList();
            var batch = new MoveBatch { Kind = kind };
            foreach (var m in plan)
            {
                if (!NamePatterns.IsImage(m.From) || !NamePatterns.IsImage(m.To) || !IsInside(m.From, roots)) { batch.Skipped++; continue; }
                if (!File.Exists(m.From)) { batch.Missing++; continue; }
                var to = m.To;
                if (Planner.Exists(to)) to = Planner.UniquePath(Path.GetDirectoryName(to), Path.GetFileName(to), Planner.Exists, null);
                if (IsInUse(m.From)) { batch.InUse++; continue; }
                try
                {
                    var dir = Path.GetDirectoryName(to);
                    var made = new List<string>();
                    for (var d = dir; !string.IsNullOrEmpty(d) && !Directory.Exists(d); d = Path.GetDirectoryName(d)) made.Add(d);
                    Directory.CreateDirectory(dir);
                    batch.CreatedDirs.AddRange(made);
                    move(m.From, to);
                    batch.Done.Add(new PlannedMove { From = m.From, To = to });
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { batch.Failed++; }
            }
            return batch;
        }

        /// <summary>Moves every file of the batch back. If the old name was taken since, the file gets a "(2)" name instead of overwriting.</summary>
        public static UndoReport Undo(MoveBatch batch, Action<string, string> move = null)
        {
            move = move ?? File.Move;
            var report = new UndoReport();
            foreach (var m in Enumerable.Reverse(batch.Done))
            {
                if (!File.Exists(m.To)) { report.Missing++; continue; }
                if (IsInUse(m.To)) { report.Failed++; continue; }
                try
                {
                    var target = m.From;
                    if (Planner.Exists(target)) { target = Planner.UniquePath(Path.GetDirectoryName(target), Path.GetFileName(target), Planner.Exists, null); report.RenamedBecauseTaken++; }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    move(m.To, target);
                    report.Restored++;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { report.Failed++; }
            }
            // Remove the year/month folders this batch created, but only if they are empty.
            foreach (var d in batch.CreatedDirs.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(x => x.Length))
            {
                try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            }
            return report;
        }
    }
}
