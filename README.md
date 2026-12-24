# Screenshot Organizer

Find your screenshots, see them as thumbnails, and sort them into `Pictures\Screenshots\yyyy\MM`, rename them by date, or move old ones to the Recycle Bin.
Part of Windows Utility Hub. One small `.exe`, no installer.

## Features
| Action | Notes |
|---|---|
| Find screenshots | Looks in `Pictures\Screenshots` (including sub-folders), Desktop, Downloads and `Videos\Captures` (top level only), plus folders you add. Image files only (png, jpg, jpeg, bmp, gif, webp). |
| What counts | Names starting with `Screenshot`, `Screen Shot`, `Snip`, `Capture` or `Annotation`, or a PNG whose pixel size equals a connected monitor's resolution (read from the PNG header only). |
| Thumbnails | Made in the background at small size and kept in memory only. Shows date, size and dimensions. |
| Filters | Location, and older than 30 days, 90 days or 1 year. |
| Organize | Moves the selected files to `Pictures\Screenshots\yyyy\MM` from the file date. Never overwrites: a clash becomes `name (2).png`. |
| Rename | `Screenshot yyyy-MM-dd HH.mm.ss.png` from the file's modified time (extension kept). |
| Move old ones to Recycle Bin | Only selected files that are at least 30 days old. Recycle Bin only, checked again right before. |
| Undo | Reverses the last Organize or Rename (also removes the empty year/month folders it created). |
| Open / Show in folder | Opens the picture, or File Explorer with the file selected. |

## Safety
- Every action shows a preview list and asks for confirmation.
- Only image files inside the listed folders are ever touched. Files open in another program are skipped.
- No permanent delete exists in the code. No network requests, nothing stored on disk (added folders last until you close the app).

## Build and test
```powershell
cd source; dotnet build -c Release            # bin\Release\net48\ScreenshotOrganizer.exe
cd ..\tests; dotnet run -c Release            # unit and temp-folder tests (generated PNGs)
dotnet run -c Release -- --live               # also: real known-folder lookup, read-only count of real folders, one dummy file to the Recycle Bin
```
Set `WUH_TEST_ROOT` to choose where the tests create their temp folders.

## Screenshots
`WUH_SAMPLE=1` shows made-up files and placeholder pictures, so real screenshots (which can hold private information) are never shown.

## Download and verify
- Download `ScreenshotOrganizer.exe` and `SHA256.txt` from the [latest release](https://github.com/tt3214/ScreenshotOrganizer/releases/latest).
- Check the file before running it: `(Get-FileHash .\ScreenshotOrganizer.exe -Algorithm SHA256).Hash` must equal the value in `SHA256.txt`.
- Or build it yourself from this source with the .NET SDK: `dotnet build source -c Release`, and run the tests with `dotnet run -c Release --project tests`.
- The exe is not code-signed yet, so Windows SmartScreen may warn on first run.

## Repository layout
- `source/`: the app. `tests/`: dependency-free test runner. `docs/`: testing notes. `assets/`: icon and screenshots.
- `shared/`: the window, theme and button code that every NeatExe tool compiles into its exe (an identical copy is in each tool's repository).

## More free Windows tools
Part of **[NeatExe](https://neatexe.com)**, a collection of free, portable Windows tools. See the [full list of tools](https://github.com/tt3214/windows-utility-hub), each open source with checksummed releases.

Tool page with download and checksum: https://neatexe.com/tools/screenshot-organizer

## Licence
[MIT](LICENSE).
