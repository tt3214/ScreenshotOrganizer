using System;
using System.IO;
using System.Runtime.InteropServices;

namespace ScreenshotOrganizer.Sys
{
    /// <summary>Looks up Windows known folders (they can be moved by the user, so paths are not guessed).</summary>
    public static class KnownFolders
    {
        public static readonly Guid Screenshots = new Guid("b7bede81-df94-4682-a7d8-57a52620b86f");
        public static readonly Guid Downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint flags, IntPtr token, out IntPtr path);

        public static string Get(Guid id)
        {
            IntPtr p;
            try
            {
                if (SHGetKnownFolderPath(id, 0, IntPtr.Zero, out p) != 0) return null;
                try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException) { return null; }
        }

        public static string ScreenshotsFolder()
        {
            var s = Get(Screenshots);
            if (!string.IsNullOrEmpty(s)) return s;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        }

        public static string DownloadsFolder()
        {
            var s = Get(Downloads);
            return !string.IsNullOrEmpty(s) ? s : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        public static string DesktopFolder() => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public static string CapturesFolder() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Captures");
    }
}
