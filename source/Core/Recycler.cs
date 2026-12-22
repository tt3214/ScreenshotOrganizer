using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScreenshotOrganizer.Core
{
    public sealed class RecycleReport
    {
        public int Moved, Changed, Missing, TooNew, InUse, Failed, NotAllowed;
        public long MovedBytes;
        public int Skipped => Changed + Missing + TooNew + InUse + Failed + NotAllowed;
    }

    /// <summary>Sends old screenshots to the Recycle Bin only. There is no permanent-delete path.</summary>
    public static class Recycler
    {
        public const int MinAgeDays = 30;

        public static bool IsOldEnough(ShotFile f, DateTime now) => f.Modified <= now.AddDays(-MinAgeDays);

        public static RecycleReport Run(IEnumerable<ShotFile> files, IEnumerable<string> allowedRoots, Action<string> delete, DateTime now)
        {
            var roots = allowedRoots.ToList();
            var report = new RecycleReport();
            foreach (var f in files)
            {
                if (!NamePatterns.IsImage(f.FullPath) || !Mover.IsInside(f.FullPath, roots)) { report.NotAllowed++; continue; }
                if (!IsOldEnough(f, now)) { report.TooNew++; continue; }
                var info = new FileInfo(f.FullPath);
                if (!info.Exists) { report.Missing++; continue; }
                if (info.Length != f.Size || info.LastWriteTime != f.Modified) { report.Changed++; continue; }
                if (Mover.IsInUse(f.FullPath)) { report.InUse++; continue; }
                try { delete(f.FullPath); report.Moved++; report.MovedBytes += f.Size; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is OperationCanceledException) { report.Failed++; }
            }
            return report;
        }
    }
}
