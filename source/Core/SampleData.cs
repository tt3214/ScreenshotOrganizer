using System;
using System.Collections.Generic;

namespace ScreenshotOrganizer.Core
{
    /// <summary>Made-up files for screenshots (WUH_SAMPLE=1), so a real PC's screenshots are never shown.</summary>
    public static class SampleData
    {
        public static List<ShotFile> Files(DateTime now)
        {
            ShotFile F(string loc, string name, long size, int daysAgo, int hour, int w, int h) =>
                new ShotFile { FullPath = @"C:\Sample\" + loc + "\\" + name, Location = loc, Size = size, Width = w, Height = h, Modified = now.Date.AddDays(-daysAgo).AddHours(hour).AddMinutes(17) };
            return new List<ShotFile>
            {
                F("Desktop", "Screenshot 2026-12-20 09.14.05.png", 412_000, 2, 9, 1920, 1080),
                F("Pictures\\Screenshots", "Screenshot (14).png", 1_240_000, 5, 14, 2560, 1440),
                F("Downloads", "Capture-recipe.png", 388_000, 12, 18, 1280, 720),
                F("Pictures\\Screenshots", "Screenshot (13).png", 905_000, 33, 11, 1920, 1080),
                F("Desktop", "Snip 2026-10-02.png", 154_000, 54, 16, 940, 610),
                F("Videos\\Captures", "Annotation 2026-09-11.png", 267_000, 102, 10, 1600, 900),
                F("Pictures\\Screenshots", "Screenshot (9).png", 1_880_000, 160, 20, 2560, 1440),
                F("Downloads", "Screen Shot 2025-12-01.png", 733_000, 386, 8, 1920, 1080),
                F("Desktop", "Screenshot 2025-11-18.png", 521_000, 399, 13, 1920, 1080),
                F("Pictures\\Screenshots", "Screenshot (2).png", 342_000, 430, 15, 1366, 768),
            };
        }
    }
}
