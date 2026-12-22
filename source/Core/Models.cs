using System;
using System.Collections.Generic;
using System.IO;

namespace ScreenshotOrganizer.Core
{
    public sealed class ScanLocation
    {
        public string Label;
        public string Path;
        public bool Recursive;
    }

    public sealed class ShotFile
    {
        public string FullPath;
        public long Size;
        public DateTime Modified;   // local time
        public int Width;           // 0 = unknown
        public int Height;
        public string Location;
        public string Name => System.IO.Path.GetFileName(FullPath);
        public string Dimensions => Width > 0 && Height > 0 ? Width + " x " + Height : "size unknown";
    }

    public sealed class ScanResult
    {
        public List<ShotFile> Files = new List<ShotFile>();
        public int Unreadable;
        public int FoldersMissing;
    }

    public sealed class PlannedMove
    {
        public string From;
        public string To;
    }

    public enum BatchKind { Organize, Rename }

    public sealed class MoveBatch
    {
        public BatchKind Kind;
        public List<PlannedMove> Done = new List<PlannedMove>();
        public List<string> CreatedDirs = new List<string>();
        public int Missing, InUse, Failed, Skipped;
        public int NotDone => Missing + InUse + Failed + Skipped;
    }

    public sealed class UndoReport
    {
        public int Restored, Missing, Failed, RenamedBecauseTaken;
    }
}
