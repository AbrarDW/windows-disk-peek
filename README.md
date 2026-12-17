# Windows Disk Peek

See what's filling up your drives, like the storage page in macOS, in a page that opens in your browser.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/folders-dark.png">
  <img src="docs/screenshots/folders-light.png" alt="The report: used space on each drive, a colored bar of file kinds, and a map of the biggest folders">
</picture>

- **Drives:** used and free space on every drive, plus a colored bar showing what kinds of files use the space (games, videos, archives, apps and more).
- **Folders:** a clickable map of your folders. Bigger boxes mean bigger folders, and you click one to open it.
- **Apps:** installed programs sorted by how much space they really use.
- **Large files:** every file of 100 MB or more, with search and a copy-path button.
- **File types:** total space used by each file extension.

Everything runs on your PC. Nothing is uploaded, and there's nothing to install.

## Screenshots

**Apps**, sorted by the space they really use:

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/apps-dark.png">
  <img src="docs/screenshots/apps-light.png" alt="The Apps tab, listing installed programs with publisher, install date and size">
</picture>

**Large files**, with search and a type filter:

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/large-files-dark.png">
  <img src="docs/screenshots/large-files-light.png" alt="The Large files tab, listing the biggest files with type, size and a copy-path button">
</picture>

The report follows your light or dark theme. These screenshots use made-up sample data.

## How to use it

1. [Download **DiskPeek.exe**](https://github.com/AbrarDW/windows-disk-peek/releases/latest/download/DiskPeek.exe).
2. Double-click it.
3. Wait 1–3 minutes while it scans. The report then opens in your browser.

Run `DiskPeek.exe` again whenever you want fresh numbers. To see the last report without rescanning, run `DiskPeek.exe -Last`.

> **Windows protected your PC?** Windows shows this warning because the app isn't code-signed. Click **More info → Run anyway**. It only reads file sizes and the list of installed programs; you can read the source in [`src`](src) or [build it yourself](#build-it-yourself).

**Include protected folders:** right-click `DiskPeek.exe` and choose **Run as administrator**. Without admin rights, a few system folders are skipped, and the report shows how many.

## Requirements

- Windows 10 (version 1607 or later) or Windows 11
- Any modern browser

## Options

From a terminal in the folder that has `DiskPeek.exe`:

```powershell
.\DiskPeek.exe -Path C:\              # scan only C:
.\DiskPeek.exe -Path D:\Games         # scan one folder
.\DiskPeek.exe -MinBigMB 500          # list only files of 500 MB or more
.\DiskPeek.exe -Depth 7               # keep more folder levels to click into (makes the report bigger)
```

| Option | Default | What it does |
| --- | --- | --- |
| `-Path` | all fixed drives | Drives or folders to scan, separated by spaces |
| `-Depth` | `5` | How many folder levels you can click into. Sizes always include everything inside. |
| `-Keep` | `60` | Most subfolders shown per folder. Smaller ones are grouped together. |
| `-MinBigMB` | `100` | Smallest size for the Large files list |
| `-Out` | `%LOCALAPPDATA%\WindowsDiskPeek\report.html` | Where to save the report |
| `-NoOpen` | off | Don't open the report when the scan finishes |
| `-Last` | off | Open the last report without scanning |
| `-Help` | off | Show the options |

## How it works

- `src/Scanner.cs` walks your drives. It skips junctions and symbolic links so nothing is counted twice.
- `src/Program.cs` reads installed programs from the Windows Uninstall registry keys and measures each program's install folder.
- `index.html` is the report page. It's built into the exe, which adds your scan results and saves everything as a single `report.html`. The page loads nothing from the internet.

## Build it yourself

You don't need to install anything; the build uses the C# compiler that comes with Windows. From PowerShell in this folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This creates `dist\DiskPeek.exe`.

Pushing a version tag such as `v1.0.0` builds the exe on GitHub and publishes it as a release, along with its SHA-256 checksum.

## Privacy

The report contains your folder and file names. It's saved on your PC at `%LOCALAPPDATA%\WindowsDiskPeek\report.html`. Don't share it unless you mean to, and delete that folder to remove it.

## Known limitations

- Microsoft Store apps aren't in the Apps list because Windows protects their folder. See **Settings → Apps → Installed apps** for those.
- Some Windows system files are hard-linked (for example in `C:\Windows\WinSxS`) and can be counted more than once, so totals can be a little higher than Windows reports.
- For apps that don't record an install folder, the size the installer reported is shown and labeled **reported**.

## License

[MIT](LICENSE)
