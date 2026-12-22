using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using ScreenshotOrganizer.Core;
using ScreenshotOrganizer.Sys;

namespace ScreenshotOrganizer.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static readonly List<string> Failures = new List<string>();

        private static int Main(string[] args)
        {
            var live = args.Contains("--live");

            Run("NamePatterns: screenshot names match", () =>
            {
                foreach (var n in new[] { "Screenshot 2026-01-01.png", "Screenshot (12).png", "screenshot.PNG", "Screen Shot 2020-01-01 at 10.png", "Snip 1.jpg", "Snipping.png", "Capture.png", "Capture 3.bmp", "Annotation 2026.png", "  Screenshot x.png" })
                    Assert(NamePatterns.LooksLikeScreenshot(n), n);
            });
            Run("NamePatterns: other names and non-images do not match", () =>
            {
                foreach (var n in new[] { "holiday.png", "My Screenshot.png", "Screenshot.txt", "Screenshot", "Capture.exe", "notes.docx", "Screenshot.png.exe", "", null })
                    Assert(!NamePatterns.LooksLikeScreenshot(n), n ?? "null");
                Assert(!NamePatterns.IsImage("a.txt") && NamePatterns.IsImage("A.JPEG") && NamePatterns.IsImage(@"C:\x\y.webp"));
            });

            Run("PngHeader: parses synthetic header", () =>
            {
                var b = Header(1920, 1080);
                int w, h;
                Assert(PngHeader.TryParse(b, b.Length, out w, out h) && w == 1920 && h == 1080);
                b = Header(65536 + 5, 3);
                Assert(PngHeader.TryParse(b, b.Length, out w, out h) && w == 65541 && h == 3, "big-endian value over 16 bits");
            });
            Run("PngHeader: rejects bad data", () =>
            {
                int w, h;
                var b = Header(10, 10);
                Assert(!PngHeader.TryParse(b, 23, out w, out h), "too short");
                Assert(!PngHeader.TryParse(null, 0, out w, out h), "null");
                var bad = (byte[])b.Clone(); bad[1] = 0; Assert(!PngHeader.TryParse(bad, bad.Length, out w, out h), "signature");
                bad = (byte[])b.Clone(); bad[12] = (byte)'X'; Assert(!PngHeader.TryParse(bad, bad.Length, out w, out h), "chunk type");
                Assert(!PngHeader.TryParse(Header(0, 5), 24, out w, out h), "zero width");
                Assert(!PngHeader.TryParse(Header(5, 0), 24, out w, out h), "zero height");
                bad = Header(10, 10); bad[16] = 0xFF; Assert(!PngHeader.TryParse(bad, 24, out w, out h), "negative / huge width");
            });
            Run("PngHeader: reads a real PNG file's size", () =>
            {
                using (var t = new Temp())
                {
                    var p = t.Png("a.png", 321, 123);
                    int w, h;
                    Assert(PngHeader.TryReadSize(p, out w, out h) && w == 321 && h == 123);
                    Assert(!PngHeader.TryReadSize(t.Bytes("b.png", new byte[] { 1, 2, 3 }), out w, out h));
                    Assert(!PngHeader.TryReadSize(Path.Combine(t.Root, "missing.png"), out w, out h));
                }
            });

            Run("Planner: organized folder and renamed name", () =>
            {
                var d = new DateTime(2026, 3, 7, 9, 5, 2);
                Assert(Planner.OrganizedFolder(@"C:\P\Screenshots", d) == @"C:\P\Screenshots\2026\03");
                Assert(Planner.RenamedName(d, ".PNG") == "Screenshot 2026-03-07 09.05.02.png");
            });
            Run("Planner: clash renaming gives (2), (3) and honours reserved names", () =>
            {
                var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\d\a.png", @"C:\d\a (2).png" };
                var res = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                Assert(Planner.UniquePath(@"C:\d", "a.png", existing.Contains, res) == @"C:\d\a (3).png");
                res.Add(@"C:\d\a (3).png");
                Assert(Planner.UniquePath(@"C:\d", "a.png", existing.Contains, res) == @"C:\d\a (4).png");
                Assert(Planner.UniquePath(@"C:\d", "b.png", existing.Contains, res) == @"C:\d\b.png");
            });
            Run("Planner: organize skips files already in place and handles clashes inside the plan", () =>
            {
                var root = @"C:\Pics\Screenshots";
                var d = new DateTime(2026, 5, 1, 10, 0, 0);
                var files = new[]
                {
                    Shot(@"C:\Users\x\Desktop\s.png", d), Shot(@"C:\Users\x\Downloads\s.png", d.AddMinutes(1)),
                    Shot(@"C:\Pics\Screenshots\2026\05\ok.png", d), Shot(@"C:\Pics\Screenshots\old.png", d),
                };
                var plan = Planner.PlanOrganize(files, root, p => false);
                Assert(plan.Count == 3, "count " + plan.Count);
                Assert(plan.Any(m => m.From.EndsWith(@"Desktop\s.png") && m.To == @"C:\Pics\Screenshots\2026\05\s.png"));
                Assert(plan.Any(m => m.From.EndsWith(@"Downloads\s.png") && m.To == @"C:\Pics\Screenshots\2026\05\s (2).png"));
                Assert(plan.Any(m => m.From.EndsWith(@"Screenshots\old.png") && m.To == @"C:\Pics\Screenshots\2026\05\old (3).png".Replace("old (3)", "old")));
                Assert(plan.All(m => !m.From.EndsWith("ok.png")));
                Assert(plan.Select(m => m.To).Distinct(StringComparer.OrdinalIgnoreCase).Count() == plan.Count, "unique targets");
            });
            Run("Planner: organize respects existing files at the destination", () =>
            {
                var d = new DateTime(2026, 5, 1);
                var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\P\2026\05\s.png" };
                var plan = Planner.PlanOrganize(new[] { Shot(@"C:\x\s.png", d) }, @"C:\P", taken.Contains);
                Assert(plan.Single().To == @"C:\P\2026\05\s (2).png");
            });
            Run("Planner: rename uses file time, skips already-correct names, avoids clashes", () =>
            {
                var t1 = new DateTime(2026, 1, 2, 3, 4, 5);
                var files = new[]
                {
                    Shot(@"C:\x\a.png", t1), Shot(@"C:\x\b.png", t1), Shot(@"C:\x\Screenshot 2026-01-02 03.04.05.png", t1),
                    Shot(@"C:\x\c.jpg", t1.AddHours(1)),
                };
                var plan = Planner.PlanRename(files, p => false);
                Assert(plan.Count == 3, "count " + plan.Count);
                var tos = plan.Select(m => m.To).ToList();
                Assert(tos.Contains(@"C:\x\Screenshot 2026-01-02 03.04.05.png".Replace("05.png", "05 (2).png")) || tos.Contains(@"C:\x\Screenshot 2026-01-02 03.04.05 (2).png"));
                Assert(tos.Contains(@"C:\x\Screenshot 2026-01-02 04.04.05.jpg"), "extension kept");
                Assert(tos.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 3);
            });
            Run("Planner: a (2)-numbered date name is not renamed to itself", () =>
            {
                var t1 = new DateTime(2026, 1, 2, 3, 4, 5);
                var f = Shot(@"C:\x\Screenshot 2026-01-02 03.04.05.png", t1);
                var g = Shot(@"C:\x\Screenshot 2026-01-02 03.04.05 (2).png", t1);
                var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { f.FullPath, g.FullPath };
                var plan = Planner.PlanRename(new[] { g }, taken.Contains);
                Assert(plan.Count == 0, "kept as is");
            });

            Run("Scanner (temp folders): finds by name and by monitor-size PNG, ignores others", () =>
            {
                using (var t = new Temp())
                {
                    t.Png("Screenshot 1.png", 100, 50);
                    t.Png("holiday.png", 100, 50);          // not by name, not a screen size
                    t.Png("random-full.png", 800, 600);     // by size
                    t.Png("Capture-x.jpg", 64, 64, ImageFormat.Jpeg);
                    t.Bytes("Screenshot notes.txt", new byte[] { 1 });
                    t.Bytes("Snip.exe", new byte[] { 1 });
                    t.Png("sub\\Screenshot deep.png", 10, 10);
                    var r = Scanner.Scan(new[] { new ScanLocation { Label = "T", Path = t.Root, Recursive = false } }, new[] { "800x600" }, CancellationToken.None);
                    var names = r.Files.Select(f => f.Name).OrderBy(x => x).ToList();
                    Assert(names.SequenceEqual(new[] { "Capture-x.jpg", "random-full.png", "Screenshot 1.png" }), string.Join("|", names));
                    var sized = r.Files.Single(f => f.Name == "random-full.png");
                    Assert(sized.Width == 800 && sized.Height == 600 && sized.Location == "T");
                    var rec = Scanner.Scan(new[] { new ScanLocation { Label = "T", Path = t.Root, Recursive = true } }, new string[0], CancellationToken.None);
                    Assert(rec.Files.Any(f => f.Name == "Screenshot deep.png") && rec.Files.All(f => f.Name != "random-full.png"));
                }
            });
            Run("Scanner: hidden files skipped, duplicates across overlapping folders counted once, missing folder counted", () =>
            {
                using (var t = new Temp())
                {
                    var hidden = t.Png("Screenshot hidden.png", 10, 10);
                    File.SetAttributes(hidden, FileAttributes.Hidden);
                    t.Png("Screenshot ok.png", 10, 10);
                    var locs = new[]
                    {
                        new ScanLocation { Label = "A", Path = t.Root, Recursive = true }, new ScanLocation { Label = "B", Path = t.Root, Recursive = true },
                        new ScanLocation { Label = "C", Path = Path.Combine(t.Root, "nope"), Recursive = true },
                    };
                    var r = Scanner.Scan(locs, null, CancellationToken.None);
                    Assert(r.Files.Count == 1 && r.Files[0].Location == "A" && r.FoldersMissing == 1);
                    File.SetAttributes(hidden, FileAttributes.Normal);
                }
            });
            Run("Scanner: sorted newest first and cancellation", () =>
            {
                using (var t = new Temp())
                {
                    var a = t.Png("Screenshot a.png", 5, 5); var b = t.Png("Screenshot b.png", 5, 5);
                    File.SetLastWriteTime(a, new DateTime(2020, 1, 1)); File.SetLastWriteTime(b, new DateTime(2021, 1, 1));
                    var r = Scanner.Scan(new[] { new ScanLocation { Label = "T", Path = t.Root } }, null, CancellationToken.None);
                    Assert(r.Files[0].Name == "Screenshot b.png");
                    var cts = new CancellationTokenSource(); cts.Cancel();
                    Throws<OperationCanceledException>(() => Scanner.Scan(new[] { new ScanLocation { Label = "T", Path = t.Root } }, null, cts.Token));
                }
            });
            Run("Locations: defaults drop missing folders; custom label", () =>
            {
                using (var t = new Temp())
                {
                    var d = Locations.Defaults(t.Root, Path.Combine(t.Root, "x"), null, t.Root);
                    Assert(d.Count == 2 && d[0].Recursive && !d[1].Recursive);
                    Assert(Locations.Custom(t.Root).Label.StartsWith("Added: WUH_TEST_DT_"));
                }
            });

            Run("Mover (temp): organize moves, never overwrites, creates folders", () =>
            {
                using (var t = new Temp())
                {
                    var src = t.Png("in\\Screenshot a.png", 20, 20);
                    var existing = t.Png("out\\2026\\02\\Screenshot a.png", 30, 30);
                    var before = File.ReadAllBytes(existing);
                    File.SetLastWriteTime(src, new DateTime(2026, 2, 10, 8, 0, 0));
                    var shot = new ShotFile { FullPath = src, Modified = File.GetLastWriteTime(src), Size = new FileInfo(src).Length };
                    var plan = Planner.PlanOrganize(new[] { shot }, Path.Combine(t.Root, "out"), Planner.Exists);
                    var batch = Mover.Apply(BatchKind.Organize, plan, new[] { Path.Combine(t.Root, "in") });
                    Assert(batch.Done.Count == 1 && batch.NotDone == 0);
                    Assert(!File.Exists(src));
                    Assert(File.Exists(Path.Combine(t.Root, "out", "2026", "02", "Screenshot a (2).png")));
                    Assert(File.ReadAllBytes(existing).SequenceEqual(before), "existing file untouched");
                }
            });
            Run("Mover: refuses non-image files, files outside chosen folders, and missing files", () =>
            {
                using (var t = new Temp())
                {
                    var txt = t.Bytes("in\\notes.txt", new byte[] { 1 });
                    var outside = t.Png("elsewhere\\Screenshot z.png", 5, 5);
                    var ok = t.Png("in\\Screenshot ok.png", 5, 5);
                    var plan = new[]
                    {
                        new PlannedMove { From = txt, To = Path.Combine(t.Root, "in", "n.png") },
                        new PlannedMove { From = ok, To = Path.Combine(t.Root, "in", "n.txt") },
                        new PlannedMove { From = outside, To = Path.Combine(t.Root, "in", "z.png") },
                        new PlannedMove { From = Path.Combine(t.Root, "in", "gone.png"), To = Path.Combine(t.Root, "in", "g2.png") },
                    };
                    var b = Mover.Apply(BatchKind.Rename, plan, new[] { Path.Combine(t.Root, "in") });
                    Assert(b.Done.Count == 0 && b.Skipped == 3 && b.Missing == 1, "skipped " + b.Skipped + " missing " + b.Missing);
                    Assert(File.Exists(txt) && File.Exists(outside) && File.Exists(ok));
                }
            });
            Run("Mover: path check is not fooled by look-alike folder names or ..", () =>
            {
                Assert(Mover.IsInside(@"C:\a\b\x.png", new[] { @"C:\a\b" }));
                Assert(!Mover.IsInside(@"C:\a\bb\x.png", new[] { @"C:\a\b" }));
                Assert(!Mover.IsInside(@"C:\a\b\..\c\x.png", new[] { @"C:\a\b" }));
                Assert(!Mover.IsInside(@"C:\a\b", new[] { @"C:\a\b" }));
                Assert(!Mover.IsInside("bad|path", new[] { @"C:\a\b" }));
            });
            Run("Mover: a file open in another program is skipped, not moved", () =>
            {
                using (var t = new Temp())
                {
                    var p = t.Png("in\\Screenshot lock.png", 5, 5);
                    using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None))
                    {
                        var b = Mover.Apply(BatchKind.Rename, new[] { new PlannedMove { From = p, To = Path.Combine(t.Root, "in", "new.png") } }, new[] { Path.Combine(t.Root, "in") });
                        Assert(b.InUse == 1 && b.Done.Count == 0);
                    }
                    Assert(File.Exists(p));
                }
            });
            Run("Mover: a failing move is counted and later files continue", () =>
            {
                using (var t = new Temp())
                {
                    var a = t.Png("in\\Screenshot a.png", 5, 5); var b = t.Png("in\\Screenshot b.png", 5, 5);
                    var calls = 0;
                    var batch = Mover.Apply(BatchKind.Rename, new[]
                    {
                        new PlannedMove { From = a, To = Path.Combine(t.Root, "in", "x1.png") }, new PlannedMove { From = b, To = Path.Combine(t.Root, "in", "x2.png") },
                    }, new[] { Path.Combine(t.Root, "in") }, (f, to) => { if (calls++ == 0) throw new IOException("boom"); File.Move(f, to); });
                    Assert(batch.Failed == 1 && batch.Done.Count == 1 && File.Exists(a) && File.Exists(Path.Combine(t.Root, "in", "x2.png")));
                }
            });
            Run("Undo (temp): organize then undo restores files and removes created empty folders", () =>
            {
                using (var t = new Temp())
                {
                    var a = t.Png("in\\Screenshot a.png", 7, 7); var b = t.Png("in\\Screenshot b.png", 8, 8);
                    File.SetLastWriteTime(a, new DateTime(2024, 12, 31, 23, 0, 0)); File.SetLastWriteTime(b, new DateTime(2025, 1, 1, 1, 0, 0));
                    var sa = new FileInfo(a); var sb = new FileInfo(b);
                    var shots = new[] { new ShotFile { FullPath = a, Modified = sa.LastWriteTime, Size = sa.Length }, new ShotFile { FullPath = b, Modified = sb.LastWriteTime, Size = sb.Length } };
                    var root = Path.Combine(t.Root, "out");
                    var batch = Mover.Apply(BatchKind.Organize, Planner.PlanOrganize(shots, root, Planner.Exists), new[] { Path.Combine(t.Root, "in") });
                    Assert(batch.Done.Count == 2 && Directory.Exists(Path.Combine(root, "2024", "12")) && Directory.Exists(Path.Combine(root, "2025", "01")));
                    var r = Mover.Undo(batch);
                    Assert(r.Restored == 2 && r.Failed == 0 && r.Missing == 0);
                    Assert(File.Exists(a) && File.Exists(b));
                    Assert(!Directory.Exists(Path.Combine(root, "2024")) && !Directory.Exists(Path.Combine(root, "2025")) && !Directory.Exists(root), "created folders removed");
                }
            });
            Run("Undo (temp): rename then undo; old name taken meanwhile gives (2); moved-away file counted; non-empty folder kept", () =>
            {
                using (var t = new Temp())
                {
                    var a = t.Png("in\\Screenshot a.png", 7, 7); var b = t.Png("in\\Screenshot b.png", 9, 9);
                    var batch = Mover.Apply(BatchKind.Rename, new[]
                    {
                        new PlannedMove { From = a, To = Path.Combine(t.Root, "in", "N1.png") }, new PlannedMove { From = b, To = Path.Combine(t.Root, "in", "N2.png") },
                    }, new[] { Path.Combine(t.Root, "in") });
                    Assert(batch.Done.Count == 2);
                    t.Png("in\\Screenshot a.png", 3, 3);                       // someone created a file with the old name
                    File.Delete(Path.Combine(t.Root, "in", "N2.png"));         // and one is gone
                    var r = Mover.Undo(batch);
                    Assert(r.Restored == 1 && r.RenamedBecauseTaken == 1 && r.Missing == 1, r.Restored + "/" + r.RenamedBecauseTaken + "/" + r.Missing);
                    Assert(File.Exists(Path.Combine(t.Root, "in", "Screenshot a (2).png")) && File.Exists(a));
                }
            });
            Run("Undo: non-empty created folder is kept", () =>
            {
                using (var t = new Temp())
                {
                    var a = t.Png("in\\Screenshot a.png", 7, 7);
                    var to = Path.Combine(t.Root, "new", "x", "a.png");
                    var batch = Mover.Apply(BatchKind.Organize, new[] { new PlannedMove { From = a, To = to } }, new[] { Path.Combine(t.Root, "in") });
                    t.Bytes("new\\x\\keep.txt", new byte[] { 1 });
                    Mover.Undo(batch);
                    Assert(File.Exists(Path.Combine(t.Root, "new", "x", "keep.txt")) && File.Exists(a));
                }
            });

            Run("Recycler: only old, unchanged, in-folder images go; others are counted (stand-in delete)", () =>
            {
                using (var t = new Temp())
                {
                    var now = new DateTime(2026, 12, 21);
                    ShotFile Make(string rel, DateTime when, byte[] data = null)
                    {
                        var p = data == null ? t.Png(rel, 6, 6) : t.Bytes(rel, data);
                        File.SetLastWriteTime(p, when);
                        var i = new FileInfo(p);
                        return new ShotFile { FullPath = p, Size = i.Length, Modified = i.LastWriteTime };
                    }
                    var old = Make("in\\Screenshot old.png", now.AddDays(-100));
                    var young = Make("in\\Screenshot young.png", now.AddDays(-3));
                    var changed = Make("in\\Screenshot chg.png", now.AddDays(-100));
                    File.SetLastWriteTime(changed.FullPath, now.AddDays(-50));
                    var gone = Make("in\\Screenshot gone.png", now.AddDays(-100)); File.Delete(gone.FullPath);
                    var txt = Make("in\\Screenshot.txt", now.AddDays(-100), new byte[] { 1 });
                    var outside = Make("other\\Screenshot out.png", now.AddDays(-100));
                    var sent = new List<string>();
                    var r = Recycler.Run(new[] { old, young, changed, gone, txt, outside }, new[] { Path.Combine(t.Root, "in") }, sent.Add, now);
                    Assert(r.Moved == 1 && sent.Single() == old.FullPath && r.TooNew == 1 && r.Changed == 1 && r.Missing == 1 && r.NotAllowed == 2, $"{r.Moved}/{r.TooNew}/{r.Changed}/{r.Missing}/{r.NotAllowed}");
                    Assert(r.MovedBytes == old.Size);
                }
            });
            Run("Recycler: a failing delete is counted; file in use is skipped", () =>
            {
                using (var t = new Temp())
                {
                    var now = new DateTime(2026, 12, 21);
                    var p = t.Png("in\\Screenshot a.png", 6, 6); File.SetLastWriteTime(p, now.AddDays(-60));
                    var i = new FileInfo(p);
                    var f = new ShotFile { FullPath = p, Size = i.Length, Modified = i.LastWriteTime };
                    var r = Recycler.Run(new[] { f }, new[] { Path.Combine(t.Root, "in") }, x => { throw new IOException("no"); }, now);
                    Assert(r.Failed == 1 && r.Moved == 0);
                    using (new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None))
                        Assert(Recycler.Run(new[] { f }, new[] { Path.Combine(t.Root, "in") }, x => { }, now).InUse == 1);
                    Assert(Recycler.IsOldEnough(f, now) && !Recycler.IsOldEnough(new ShotFile { Modified = now.AddDays(-29) }, now));
                }
            });
            Run("SampleData and SizeFormat", () =>
            {
                var s = SampleData.Files(new DateTime(2026, 12, 21));
                Assert(s.Count == 10 && s.All(f => f.FullPath.StartsWith(@"C:\Sample\")) && s.Any(f => f.Modified < new DateTime(2026, 1, 1)));
                Assert(SizeFormat.Format(1536, System.Globalization.CultureInfo.InvariantCulture) == "1.5 KB");
            });
            Run("FolderGuard refuses system folders", () =>
            {
                Assert(FolderGuard.WhyProtected(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) != null);
                Assert(FolderGuard.WhyProtected(Path.GetTempPath()) == null);
            });

            if (live)
            {
                Run("LIVE: known folders resolve to rooted paths", () =>
                {
                    Assert(Path.IsPathRooted(KnownFolders.ScreenshotsFolder()) && Path.IsPathRooted(KnownFolders.DownloadsFolder()));
                    Assert(Path.IsPathRooted(KnownFolders.DesktopFolder()) && Path.IsPathRooted(KnownFolders.CapturesFolder()));
                });
                Run("LIVE: read-only scan of the real default folders (count only)", () =>
                {
                    var locs = Locations.Defaults(KnownFolders.ScreenshotsFolder(), KnownFolders.DesktopFolder(), KnownFolders.DownloadsFolder(), KnownFolders.CapturesFolder());
                    var r = Scanner.Scan(locs, new[] { "1920x1080" }, CancellationToken.None);
                    Console.WriteLine("     real folders: " + locs.Count + " found, " + r.Files.Count + " screenshots (names not shown)");
                });
                Run("LIVE: RecycleBin.Send moves one dummy temp file (via Recycler)", () =>
                {
                    using (var t = new Temp())
                    {
                        var now = DateTime.Now;
                        var p = t.Png("in\\Screenshot WUH_TEST_dummy.png", 4, 4); File.SetLastWriteTime(p, now.AddDays(-60));
                        var i = new FileInfo(p);
                        var r = Recycler.Run(new[] { new ShotFile { FullPath = p, Size = i.Length, Modified = i.LastWriteTime } }, new[] { Path.Combine(t.Root, "in") }, RecycleBin.Send, now);
                        Assert(r.Moved == 1 && !File.Exists(p), "moved " + r.Moved);
                    }
                });
            }

            Console.WriteLine();
            Console.WriteLine(_passed + " passed, " + Failures.Count + " failed");
            foreach (var f in Failures) Console.WriteLine("  FAILED: " + f);
            return Failures.Count == 0 ? 0 : 1;
        }

        private static ShotFile Shot(string path, DateTime when) => new ShotFile { FullPath = path, Modified = when, Size = 1000 };

        private static byte[] Header(int w, int h)
        {
            var b = new byte[24];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(b, 0);
            b[11] = 13; b[12] = (byte)'I'; b[13] = (byte)'H'; b[14] = (byte)'D'; b[15] = (byte)'R';
            b[16] = (byte)(w >> 24); b[17] = (byte)(w >> 16); b[18] = (byte)(w >> 8); b[19] = (byte)w;
            b[20] = (byte)(h >> 24); b[21] = (byte)(h >> 16); b[22] = (byte)(h >> 8); b[23] = (byte)h;
            return b;
        }

        private sealed class Temp : IDisposable
        {
            public readonly string Root;
            public Temp()
            {
                var baseDir = Environment.GetEnvironmentVariable("WUH_TEST_ROOT");
                if (string.IsNullOrEmpty(baseDir)) baseDir = Path.GetTempPath();
                Root = Path.Combine(baseDir, "WUH_TEST_DT_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Root);
            }
            public string Bytes(string rel, byte[] data)
            {
                var p = Path.Combine(Root, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, data);
                return p;
            }
            public string Png(string rel, int w, int h, ImageFormat fmt = null)
            {
                var p = Path.Combine(Root, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                using (var bmp = new Bitmap(w, h)) bmp.Save(p, fmt ?? ImageFormat.Png);
                return p;
            }
            public void Dispose()
            {
                try
                {
                    foreach (var f in Directory.GetFiles(Root, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                    Directory.Delete(Root, true);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Console.WriteLine("    (temp cleanup issue: " + ex.Message + ")"); }
            }
        }

        private static void Run(string name, Action test)
        {
            try { test(); _passed++; Console.WriteLine("ok   " + name); }
            catch (Exception ex) { Failures.Add(name + ": " + ex.Message); Console.WriteLine("FAIL " + name + ": " + ex.Message); }
        }

        private static void Assert(bool condition, string message = "assertion failed") { if (!condition) throw new Exception(message); }

        private static void Throws<T>(Action a) where T : Exception
        {
            try { a(); } catch (T) { return; }
            throw new Exception("expected " + typeof(T).Name);
        }
    }
}
