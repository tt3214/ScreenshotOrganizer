using System;
using System.Drawing;
using System.Windows.Forms;
using ScreenshotOrganizer.Core;
using WUH.Shared;

namespace ScreenshotOrganizer.UI
{
    /// <summary>A grid of tiles: thumbnail on the left, name, date/size and dimensions on the right.</summary>
    public sealed class ThumbGrid : ListView
    {
        private readonly Theme _theme;
        private readonly Func<ShotFile, Bitmap> _thumb;
        private readonly float _scale;
        public const int ThumbW = 120, ThumbH = 76;

        public ThumbGrid(Theme theme, float scale, Func<ShotFile, Bitmap> thumb)
        {
            _theme = theme; _thumb = thumb; _scale = scale;
            View = View.Tile;
            TileSize = new Size((theme == null ? 0 : 0) + S(398), S(94));
            OwnerDraw = true;
            MultiSelect = true;
            HideSelection = false;
            BorderStyle = BorderStyle.FixedSingle;
            BackColor = theme.InputBackground;
            ForeColor = theme.Text;
            DoubleBuffered = true;
            ShowItemToolTips = true;
        }

        private int S(int px) => (int)Math.Round(px * _scale);

        protected override void OnDrawItem(DrawListViewItemEventArgs e)
        {
            var f = e.Item.Tag as ShotFile;
            var r = e.Bounds;
            r.Inflate(-S(3), -S(3));
            var sel = e.Item.Selected;
            using (var bg = new SolidBrush(sel ? _theme.Primary : _theme.Surface)) e.Graphics.FillRectangle(bg, r);
            using (var pen = new Pen(sel ? _theme.Primary : _theme.Border)) e.Graphics.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
            if (f == null) return;

            var tw = S(ThumbW); var th = S(ThumbH);
            var box = new Rectangle(r.X + S(8), r.Y + (r.Height - th) / 2, tw, th);
            using (var back = new SolidBrush(_theme.InputBackground)) e.Graphics.FillRectangle(back, box);
            var bmp = _thumb(f);
            if (bmp != null)
            {
                var k = Math.Min((double)tw / bmp.Width, (double)th / bmp.Height);
                var w = (int)(bmp.Width * k); var h = (int)(bmp.Height * k);
                e.Graphics.DrawImage(bmp, box.X + (tw - w) / 2, box.Y + (th - h) / 2, w, h);
            }
            else
                TextRenderer.DrawText(e.Graphics, "Loading...", Font, box, _theme.MutedText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            using (var pen = new Pen(_theme.Border)) e.Graphics.DrawRectangle(pen, box.X, box.Y, box.Width - 1, box.Height - 1);

            var tx = box.Right + S(8);
            var textW = r.Right - tx - S(6);
            var main = sel ? _theme.OnPrimary : _theme.Text;
            var muted = sel ? _theme.OnPrimary : _theme.MutedText;
            var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            using (var bold = new Font(Font, FontStyle.Bold))
                TextRenderer.DrawText(e.Graphics, f.Name, bold, new Rectangle(tx, r.Y + S(8), textW, S(20)), main, flags);
            TextRenderer.DrawText(e.Graphics, f.Modified.ToString("d") + "  " + f.Modified.ToString("t"), Font, new Rectangle(tx, r.Y + S(30), textW, S(18)), muted, flags);
            TextRenderer.DrawText(e.Graphics, SizeFormat.Format(f.Size) + "  -  " + f.Dimensions, Font, new Rectangle(tx, r.Y + S(48), textW, S(18)), muted, flags);
            TextRenderer.DrawText(e.Graphics, f.Location, Font, new Rectangle(tx, r.Y + S(66), textW, S(18)), muted, flags);
        }
    }
}
