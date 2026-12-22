using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ScreenshotOrganizer.Core;
using ScreenshotOrganizer.Sys;
using WUH.Shared;

namespace ScreenshotOrganizer.UI
{
    public sealed class MainForm : UtilityForm
    {
        private const string AppName = "Screenshot Organizer";
        private readonly bool _sample;
        private readonly StatusPanel _status;
        private readonly ComboBox _locCombo, _ageCombo;
        private readonly Button _add, _rescan, _selectAll, _clear, _open, _show, _undo, _organize, _rename, _recycle;
        private readonly ThumbGrid _grid;
        private readonly Label _summary;
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 250 };
        private readonly Bitmap _noPreview;
        private readonly List<ScanLocation> _locations = new List<ScanLocation>();
        private readonly string _organizeRoot;
        private ConcurrentDictionary<string, Bitmap> _thumbs = new ConcurrentDictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private CancellationTokenSource _thumbCts;
        private List<ShotFile> _all = new List<ShotFile>();
        private List<ShotFile> _shown = new List<ShotFile>();
        private MoveBatch _lastBatch;
        private bool _busy, _updating;

        public MainForm() : base(AppName, "Find your screenshots, sort them into year and month folders, rename them by date, or clear out old ones.", 820)
        {
            _sample = Environment.GetEnvironmentVariable("WUH_SAMPLE") == "1";
            _organizeRoot = KnownFolders.ScreenshotsFolder();
            _noPreview = MakeNoPreview();

            var filters = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, S(6)) };
            _locCombo = Combo("Location filter", 200);
            _ageCombo = Combo("Age filter", 170);
            _ageCombo.Items.AddRange(new object[] { "Any age", "Older than 30 days", "Older than 90 days", "Older than 1 year" });
            _ageCombo.SelectedIndex = 0;
            _add = SecondaryButton("Add folder...", 120);
            _rescan = SecondaryButton("Scan again", 110);
            _add.Margin = new Padding(S(12), 0, S(8), 0);
            _rescan.Margin = Padding.Empty;
            filters.Controls.AddRange(new Control[]
            {
                Lbl("Location", 0), _locCombo, Lbl("Age", S(12)), _ageCombo, _add, _rescan,
            });
            Root.Controls.Add(filters);

            _status = NewStatusPanel();
            Root.Controls.Add(_status);

            _grid = new ThumbGrid(Theme, UiScale, ThumbFor)
            {
                Size = new Size(ContentWidth, S(318)), Margin = new Padding(0, S(2), 0, S(6)), AccessibleName = "Screenshots",
            };
            Root.Controls.Add(_grid);

            var helpers = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, S(4)) };
            _selectAll = SecondaryButton("Select all shown", 140);
            _clear = SecondaryButton("Clear selection", 130);
            _open = SecondaryButton("Open", 80);
            _show = SecondaryButton("Show in folder", 130);
            _undo = SecondaryButton("Undo last move/rename", 190);
            foreach (var b in new[] { _selectAll, _clear, _open, _show }) b.Margin = new Padding(0, 0, S(8), 0);
            _undo.Margin = Padding.Empty;
            helpers.Controls.AddRange(new Control[] { _selectAll, _clear, _open, _show, _undo });
            Root.Controls.Add(helpers);

            _summary = new Label { AutoSize = true, ForeColor = Theme.MutedText, Font = new Font("Segoe UI", 8.75f), Margin = new Padding(0, S(2), 0, S(10)), UseMnemonic = false };
            Root.Controls.Add(_summary);

            _organize = PrimaryButton("Organize by year/month", 190);
            _rename = SecondaryButton("Rename by date", 140);
            _recycle = SecondaryButton("Move old ones to Recycle Bin", 220);
            var close = SecondaryButton("Close");
            Root.Controls.Add(ButtonRow(close, _recycle, _rename, _organize));
            Root.Controls.Add(FooterLabel("Version " + Version + "  -  Only image files in the folders listed here are touched. Nothing is overwritten or deleted for good, and nothing is sent over the internet."));

            _locCombo.SelectedIndexChanged += (s, e) => { if (!_updating) ApplyFilter(); };
            _ageCombo.SelectedIndexChanged += (s, e) => { if (!_updating) ApplyFilter(); };
            _add.Click += (s, e) => AddFolder();
            _rescan.Click += (s, e) => StartScan(null);
            _selectAll.Click += (s, e) => { _updating = true; foreach (ListViewItem i in _grid.Items) i.Selected = true; _updating = false; UpdateButtons(); };
            _clear.Click += (s, e) => _grid.SelectedItems.Clear();
            _open.Click += (s, e) => OpenSelected(false);
            _show.Click += (s, e) => OpenSelected(true);
            _grid.DoubleClick += (s, e) => OpenSelected(false);
            _grid.SelectedIndexChanged += (s, e) => { if (!_updating) UpdateButtons(); };
            _undo.Click += (s, e) => UndoLast();
            _organize.Click += (s, e) => DoMove(BatchKind.Organize);
            _rename.Click += (s, e) => DoMove(BatchKind.Rename);
            _recycle.Click += (s, e) => DoRecycle();
            close.Click += (s, e) => Close();
            _timer.Tick += (s, e) => _grid.Invalidate();
            Disposed += (s, e) => { _timer.Dispose(); StopThumbs(); DisposeThumbs(_thumbs); _noPreview.Dispose(); };
            FormClosing += (s, e) => StopThumbs();
            CancelButton = close;
            UpdateButtons();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _grid.Select();
            if (_sample) LoadSample(); else StartScan(null);
        }

        // ---------- helpers for building the window ----------
        private ComboBox Combo(string name, int width) => new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Width = S(width), FlatStyle = FlatStyle.Flat, BackColor = Theme.InputBackground,
            ForeColor = Theme.Text, Margin = new Padding(0, S(4), 0, 0), AccessibleName = name,
        };

        private Label Lbl(string text, int left) => new Label
        {
            Text = text, AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(left, S(8), S(6), 0), UseMnemonic = false,
        };

        private Bitmap MakeNoPreview()
        {
            var b = new Bitmap(ThumbGrid.ThumbW, ThumbGrid.ThumbH);
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Theme.Surface);
                TextRenderer.DrawText(g, "No preview", Font, new Rectangle(0, 0, b.Width, b.Height), Theme.MutedText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            return b;
        }

        // ---------- scanning ----------
        private void LoadSample()
        {
            _all = SampleData.Files(DateTime.Now);
            for (var i = 0; i < _all.Count; i++) _thumbs[_all[i].FullPath] = SampleArt.Make(i, ThumbGrid.ThumbW * 2, ThumbGrid.ThumbH * 2);
            FillLocationCombo(_all.Select(f => f.Location).Distinct().ToList());
            ApplyFilter();
            _status.Show(StatusKind.Info, SizeFormat.Count(_all.Count, "screenshot", "screenshots") + " found.", "Looked in 4 folders. Thumbnails are made up for this sample.");
        }

        private List<ScanLocation> CurrentLocations()
        {
            var list = Locations.Defaults(_organizeRoot, KnownFolders.DesktopFolder(), KnownFolders.DownloadsFolder(), KnownFolders.CapturesFolder());
            foreach (var l in _locations) if (!list.Any(x => Planner.SamePath(x.Path, l.Path))) list.Add(l);
            return list;
        }

        private void FillLocationCombo(List<string> labels)
        {
            var keep = _locCombo.SelectedItem as string;
            _updating = true;
            _locCombo.Items.Clear();
            _locCombo.Items.Add("All locations");
            foreach (var l in labels) _locCombo.Items.Add(l);
            var idx = keep == null ? 0 : _locCombo.Items.IndexOf(keep);
            _locCombo.SelectedIndex = idx < 0 ? 0 : idx;
            _updating = false;
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _locCombo.Enabled = _ageCombo.Enabled = _add.Enabled = _rescan.Enabled = !busy;
            UpdateButtons();
        }

        private void StartScan(string afterMessage, StatusKind afterKind = StatusKind.Success, string afterDetail = null)
        {
            if (_busy) return;
            var locs = CurrentLocations();
            var sizes = new HashSet<string>(Screen.AllScreens.Select(s => Scanner.SizeKey(s.Bounds.Width, s.Bounds.Height)));
            SetBusy(true);
            _status.Show(StatusKind.Progress, "Looking for screenshots...", "Reading folder contents only. Pictures are not opened yet.");
            StopThumbs();
            Task.Run(() => Scanner.Scan(locs, sizes, CancellationToken.None)).ContinueWith(t =>
            {
                try { BeginInvoke((Action)(() => ScanFinished(t, locs, afterMessage, afterKind, afterDetail))); } catch (InvalidOperationException) { }
            });
        }

        private void ScanFinished(Task<ScanResult> t, List<ScanLocation> locs, string afterMessage, StatusKind afterKind, string afterDetail)
        {
            SetBusy(false);
            if (t.IsFaulted)
            {
                _status.Show(StatusKind.Error, "The scan could not finish.", "Windows reported a problem reading the folders. Try Scan again.");
                return;
            }
            var r = t.Result;
            _all = r.Files;
            DisposeThumbs(_thumbs);
            _thumbs = new ConcurrentDictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
            FillLocationCombo(locs.Select(l => l.Label).ToList());
            ApplyFilter();
            StartThumbs(_all);
            var skipped = new List<string>();
            if (r.Unreadable > 0) skipped.Add(SizeFormat.Count(r.Unreadable, "item", "items") + " could not be read");
            if (r.FoldersMissing > 0) skipped.Add(SizeFormat.Count(r.FoldersMissing, "folder", "folders") + " not found");
            var detail = "Looked in " + SizeFormat.Count(locs.Count, "folder", "folders") + ". " + (skipped.Count > 0 ? "Skipped: " + string.Join(", ", skipped) + "." : "");
            if (afterMessage != null) _status.Show(afterKind, afterMessage, afterDetail);
            else _status.Show(r.Files.Count == 0 ? StatusKind.Info : StatusKind.Success,
                r.Files.Count == 0 ? "No screenshots found." : SizeFormat.Count(r.Files.Count, "screenshot", "screenshots") + " found.", detail);
        }

        // ---------- thumbnails ----------
        private Bitmap ThumbFor(ShotFile f) => _thumbs.TryGetValue(f.FullPath, out var b) ? b : null;

        private void StopThumbs()
        {
            try { _thumbCts?.Cancel(); } catch (ObjectDisposedException) { }
            _timer.Stop();
        }

        private void StartThumbs(List<ShotFile> files)
        {
            _thumbCts = new CancellationTokenSource();
            var cts = _thumbCts;
            var dict = _thumbs;
            var list = files.ToList();
            _timer.Start();
            Task.Run(() =>
            {
                foreach (var f in list)
                {
                    if (cts.IsCancellationRequested) break;
                    dict[f.FullPath] = MakeThumb(f) ?? _noPreview;
                }
            }).ContinueWith(_ =>
            {
                try { BeginInvoke((Action)(() => { if (!cts.IsCancellationRequested) { _timer.Stop(); _grid.Invalidate(); } })); } catch (InvalidOperationException) { }
            });
        }

        private static Bitmap MakeThumb(ShotFile f)
        {
            try
            {
                if (f.Size > 40L * 1024 * 1024) return null;
                using (var fs = new FileStream(f.FullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var img = Image.FromStream(fs, false, false))
                {
                    if (f.Width == 0) { f.Width = img.Width; f.Height = img.Height; }
                    var k = Math.Min((double)ThumbGrid.ThumbW * 2 / img.Width, (double)ThumbGrid.ThumbH * 2 / img.Height);
                    var w = Math.Max(1, (int)(img.Width * k)); var h = Math.Max(1, (int)(img.Height * k));
                    var bmp = new Bitmap(w, h);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.DrawImage(img, 0, 0, w, h);
                    }
                    return bmp;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is OutOfMemoryException || ex is ArgumentException || ex is ExternalException) { return null; }
        }

        private void DisposeThumbs(ConcurrentDictionary<string, Bitmap> d)
        {
            foreach (var b in d.Values.Distinct().ToList()) if (b != null && !ReferenceEquals(b, _noPreview)) b.Dispose();
            d.Clear();
        }

        // ---------- list ----------
        private void ApplyFilter()
        {
            var loc = _locCombo.SelectedIndex > 0 ? (string)_locCombo.SelectedItem : null;
            var days = new[] { 0, 30, 90, 365 }[Math.Max(0, _ageCombo.SelectedIndex)];
            var cutoff = DateTime.Now.AddDays(-days);
            _shown = _all.Where(f => (loc == null || f.Location == loc) && (days == 0 || f.Modified <= cutoff)).ToList();
            _updating = true;
            _grid.BeginUpdate();
            _grid.Items.Clear();
            foreach (var f in _shown) _grid.Items.Add(new ListViewItem(f.Name) { Tag = f, ToolTipText = _sample ? f.Name : f.FullPath });
            _grid.EndUpdate();
            _updating = false;
            UpdateButtons();
        }

        private List<ShotFile> Selected() => _grid.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).OfType<ShotFile>().ToList();

        private void UpdateButtons()
        {
            var sel = Selected();
            var has = sel.Count > 0 && !_busy;
            _organize.Enabled = _rename.Enabled = _recycle.Enabled = _open.Enabled = _show.Enabled = has;
            _selectAll.Enabled = _shown.Count > 0 && !_busy;
            _clear.Enabled = has;
            _undo.Enabled = _lastBatch != null && !_busy;
            _summary.Text = sel.Count == 0
                ? SizeFormat.Count(_shown.Count, "screenshot", "screenshots") + " shown. Select the ones to work on; double-click one to open it."
                : SizeFormat.Count(sel.Count, "screenshot", "screenshots") + " selected, " + SizeFormat.Format(sel.Sum(f => f.Size)) + ".";
        }

        private void OpenSelected(bool showInFolder)
        {
            if (_sample) return;
            var f = Selected().FirstOrDefault();
            if (f == null) return;
            try
            {
                if (showInFolder) Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + f.FullPath + "\"") { UseShellExecute = true });
                else Process.Start(new ProcessStartInfo(f.FullPath) { UseShellExecute = true });
            }
            catch (Win32Exception) { _status.Show(StatusKind.Warning, "That could not be opened.", "The file may have been moved. Select Scan again."); }
        }

        private void AddFolder()
        {
            using (var d = new FolderBrowserDialog { Description = "Choose another folder that holds screenshots", ShowNewFolderButton = false })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var why = FolderGuard.WhyProtected(d.SelectedPath);
                if (why != null) { _status.Show(StatusKind.Warning, "This folder cannot be used.", why); return; }
                if (CurrentLocations().Any(l => Planner.SamePath(l.Path, d.SelectedPath))) { _status.Show(StatusKind.Info, "That folder is already included."); return; }
                _locations.Add(Locations.Custom(d.SelectedPath));
                StartScan(null);
            }
        }

        // ---------- actions ----------
        private IEnumerable<string> AllowedRoots() => CurrentLocations().Select(l => l.Path).Concat(new[] { _organizeRoot });

        private static string Rel(string path) => Path.GetFileName(path);

        private void DoMove(BatchKind kind)
        {
            if (_busy) return;
            var files = Selected();
            if (files.Count == 0) return;
            var plan = kind == BatchKind.Organize ? Planner.PlanOrganize(files, _organizeRoot, Planner.Exists) : Planner.PlanRename(files, Planner.Exists);
            if (plan.Count == 0)
            {
                _status.Show(StatusKind.Info, "Nothing to change.", kind == BatchKind.Organize ? "The selected screenshots are already in their year and month folders." : "The selected screenshots already have date names.");
                return;
            }
            var rows = plan.Select(m => new[] { _sample ? Rel(m.From) : m.From, kind == BatchKind.Organize ? (_sample ? @"...\Screenshots\" + Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(m.To))) + "\\" + Path.GetFileName(Path.GetDirectoryName(m.To)) + "\\" + Rel(m.To) : m.To) : Rel(m.To) }).ToList();
            var title = kind == BatchKind.Organize ? "Organize by year and month" : "Rename by date";
            var intro = (kind == BatchKind.Organize
                ? "These " + SizeFormat.Count(plan.Count, "file", "files") + " will be moved into " + (_sample ? @"Pictures\Screenshots\yyyy\MM" : _organizeRoot + "\\yyyy\\MM") + ". Nothing is overwritten."
                : "These " + SizeFormat.Count(plan.Count, "file", "files") + " will be renamed from their file date. Nothing is overwritten.") + " You can undo this.";
            using (var dlg = new PreviewDialog(title, intro, "Now", kind == BatchKind.Organize ? "Will be moved to" : "New name", rows, kind == BatchKind.Organize ? "Move " + plan.Count : "Rename " + plan.Count))
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            if (_sample) return;

            var roots = AllowedRoots().ToList();
            SetBusy(true);
            _status.Show(StatusKind.Progress, kind == BatchKind.Organize ? "Moving screenshots..." : "Renaming screenshots...", "Files that are open in another program are skipped.");
            Task.Run(() => Mover.Apply(kind, plan, roots)).ContinueWith(t =>
            {
                try { BeginInvoke((Action)(() => MoveFinished(t, kind))); } catch (InvalidOperationException) { }
            });
        }

        private void MoveFinished(Task<MoveBatch> t, BatchKind kind)
        {
            SetBusy(false);
            if (t.IsFaulted) { _status.Show(StatusKind.Error, "Something went wrong.", "Select Scan again to see what is where."); return; }
            var b = t.Result;
            if (b.Done.Count > 0) _lastBatch = b;
            var skipped = new List<string>();
            if (b.InUse > 0) skipped.Add(b.InUse + " in use by another program");
            if (b.Missing > 0) skipped.Add(b.Missing + " missing");
            if (b.Failed > 0) skipped.Add(b.Failed + " could not be moved");
            if (b.Skipped > 0) skipped.Add(b.Skipped + " not allowed");
            var verb = kind == BatchKind.Organize ? "Moved " : "Renamed ";
            StartScan(verb + SizeFormat.Count(b.Done.Count, "screenshot", "screenshots") + ".",
                b.NotDone == 0 ? StatusKind.Success : StatusKind.Warning,
                (b.NotDone == 0 ? "" : "Skipped: " + string.Join(", ", skipped) + ". ") + (b.Done.Count > 0 ? "Use Undo last move/rename to put them back." : ""));
        }

        private void UndoLast()
        {
            var b = _lastBatch;
            if (b == null || _busy) return;
            if (MessageBox.Show(this, "Put " + SizeFormat.Count(b.Done.Count, "screenshot", "screenshots") + " back where " + (b.Kind == BatchKind.Organize ? "they were?" : "they were, with their old names?"),
                "Undo last " + (b.Kind == BatchKind.Organize ? "move" : "rename"), MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;
            _lastBatch = null;
            SetBusy(true);
            Task.Run(() => Mover.Undo(b)).ContinueWith(t =>
            {
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        SetBusy(false);
                        if (t.IsFaulted) { StartScan("Undo could not finish.", StatusKind.Warning, "Select Scan again to see what is where."); return; }
                        var r = t.Result;
                        var extra = new List<string>();
                        if (r.Missing > 0) extra.Add(r.Missing + " no longer there");
                        if (r.Failed > 0) extra.Add(r.Failed + " could not be moved back");
                        if (r.RenamedBecauseTaken > 0) extra.Add(r.RenamedBecauseTaken + " got a (2) name because the old name was taken");
                        StartScan("Put back " + SizeFormat.Count(r.Restored, "screenshot", "screenshots") + ".", extra.Count == 0 ? StatusKind.Success : StatusKind.Warning, extra.Count == 0 ? null : string.Join("; ", extra) + ".");
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        private void DoRecycle()
        {
            if (_busy) return;
            var files = Selected();
            var now = DateTime.Now;
            var old = files.Where(f => Recycler.IsOldEnough(f, now)).ToList();
            if (old.Count == 0)
            {
                _status.Show(StatusKind.Info, "None of the selected screenshots is older than " + Recycler.MinAgeDays + " days.", "Only older screenshots can be moved to the Recycle Bin. Use the Age filter to find them.");
                return;
            }
            var rows = old.Select(f => new[] { _sample ? f.Name : f.FullPath, f.Modified.ToString("d") + ", " + SizeFormat.Format(f.Size) }).ToList();
            var tooNew = files.Count - old.Count;
            var intro = "These " + SizeFormat.Count(old.Count, "screenshot", "screenshots") + " (" + SizeFormat.Format(old.Sum(f => f.Size)) + ") go to the Recycle Bin, where you can restore them." +
                        (tooNew > 0 ? " " + SizeFormat.Count(tooNew, "newer one", "newer ones") + " in your selection will be left alone." : "");
            using (var dlg = new PreviewDialog("Move old screenshots to the Recycle Bin", intro, "File", "Date and size", rows, "Move " + old.Count + " to Recycle Bin"))
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            if (_sample) return;

            var roots = AllowedRoots().ToList();
            SetBusy(true);
            _status.Show(StatusKind.Progress, "Moving to the Recycle Bin...", "Each file is checked again first.");
            Task.Run(() => Recycler.Run(old, roots, RecycleBin.Send, DateTime.Now)).ContinueWith(t =>
            {
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        SetBusy(false);
                        if (t.IsFaulted) { StartScan("Stopped before everything was moved.", StatusKind.Warning, "Check the list below."); return; }
                        var r = t.Result;
                        var s = new List<string>();
                        if (r.Changed > 0) s.Add(r.Changed + " changed");
                        if (r.Missing > 0) s.Add(r.Missing + " missing");
                        if (r.InUse > 0) s.Add(r.InUse + " in use");
                        if (r.Failed > 0) s.Add(r.Failed + " could not be moved");
                        StartScan("Moved " + SizeFormat.Count(r.Moved, "screenshot", "screenshots") + " (" + SizeFormat.Format(r.MovedBytes) + ") to the Recycle Bin.",
                            r.Skipped == 0 ? StatusKind.Success : StatusKind.Warning,
                            r.Skipped == 0 ? "You can restore them from the Recycle Bin." : "Skipped: " + string.Join(", ", s) + ".");
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }
    }
}
