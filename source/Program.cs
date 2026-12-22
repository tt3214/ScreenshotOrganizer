using System;
using ScreenshotOrganizer.UI;
using WUH.Shared;

namespace ScreenshotOrganizer
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args) => UtilityForm.RunApp("Screenshot Organizer", () => new MainForm());
    }
}
