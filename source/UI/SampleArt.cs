using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ScreenshotOrganizer.UI
{
    /// <summary>Simple coloured placeholder pictures for WUH_SAMPLE screenshots (never real screenshots).</summary>
    public static class SampleArt
    {
        private static readonly Color[] Palette =
        {
            Color.FromArgb(124, 58, 237), Color.FromArgb(14, 116, 144), Color.FromArgb(190, 80, 60), Color.FromArgb(40, 120, 80),
            Color.FromArgb(180, 130, 20), Color.FromArgb(70, 90, 170),
        };

        public static Bitmap Make(int index, int w, int h)
        {
            var c = Palette[index % Palette.Length];
            var bmp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var br = new LinearGradientBrush(new Rectangle(0, 0, w, h), ControlPaint.Light(c, 0.5f), c, 45f)) g.FillRectangle(br, 0, 0, w, h);
                using (var win = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
                    g.FillRectangle(win, w / 8, h / 6, w * 3 / 4, h * 2 / 3);
                using (var bar = new SolidBrush(c)) g.FillRectangle(bar, w / 8, h / 6, w * 3 / 4, h / 9);
                using (var line = new SolidBrush(Color.FromArgb(120, c)))
                    for (var i = 0; i < 3; i++) g.FillRectangle(line, w / 8 + w / 24, h * 2 / 5 + i * (h / 8), (w * 3 / 4) * (7 - i) / 10, h / 18);
            }
            return bmp;
        }
    }
}
