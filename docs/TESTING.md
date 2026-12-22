# Screenshot Organizer: testing record

Only results that were actually observed are recorded here.

## Environment
| | |
|---|---|
| OS | Windows 11 Home 26H2 (build 26300) |
| Date | 2026-12-21 |
| Rights | Standard (not elevated) process |

## Automated tests
`cd tests; dotnet run -c Release -- --live`: 30 passed, 0 failed (27 without `--live`, plus 3 live).
- Name patterns: Screenshot*, Screenshot (n), Screen Shot*, Snip*, Capture*, Annotation* match (any case); other names, non-image extensions and null do not.
- PNG header parsing: synthetic bytes (1920x1080, a value over 16 bits), too short, null, bad signature, bad chunk type, zero and huge sizes; a real generated PNG file; a non-PNG and a missing file.
- Destination path building (`yyyy\MM`), date name building, clash naming ((2), (3), reserved names inside one plan), organize skipping files already in place, rename skipping correct names and `(n)` variants.
- Scanner on temp folders with generated PNG/JPEG files: by name, by screen-sized PNG, non-images ignored, sub-folders only when asked, hidden files skipped, overlapping folders counted once, missing folder counted, newest first, cancellation.
- Mover on temp folders: move into new folders, existing file never overwritten, non-image / outside-folder / missing files refused, path check against look-alike folders and `..`, file locked by another handle skipped, a failing move counted while the rest continue.
- Undo: organize then undo restores files and removes created empty folders; old name taken meanwhile gives `(2)`; vanished file counted; non-empty folder kept.
- Recycle: only old, unchanged, in-folder images are sent (stand-in delete); too new, changed, missing, wrong type and outside files counted; failing delete and locked file counted.
- Live: known-folder lookup; a read-only scan of the real default folders (only the count was looked at, no names); `RecycleBin.Send` on one dummy temp PNG (this leaves one tiny dummy file in the Recycle Bin).

## Manual checks
- [x] Sample data renders in light and dark mode without clipping (2026-12-21).
- [x] Release exe, normal (non-sample) start: scanned the real folders in the background; the window never reported "Not responding" over 6 s; CPU idle afterwards (0 ms in 3 s); about 43 MB memory.
- [x] Release exe: 97280 bytes, Microsoft Defender found no threats.

## Not tested
- [ ] Clicking through the real window: Organize, Rename, Recycle and Undo were exercised through the Core functions on temp folders, not by clicking in the app (and the confirmation dialogs were not opened).
- [ ] The Add folder dialog, Open and Show in folder.
- [ ] Thumbnails of real photos (the generated test PNGs were only read by the scanner; the thumbnail code ran in the real app against the user's real folders but its output was not inspected, to avoid seeing private images).
- [ ] Very large folders (thousands of screenshots) for speed and memory; very large images (over 40 MB get no thumbnail by design).
- [ ] OneDrive-synced or network folders, cloud placeholders, files over 260 characters.
- [ ] Multiple monitors with different resolutions; Windows 10; high DPI (150 % and above).
