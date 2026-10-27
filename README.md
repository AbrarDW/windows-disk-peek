# Storage Viewer for Windows

See what's filling up your drives, like the storage page in macOS, in a page that opens in your browser.

- **Drives:** used and free space on every drive, plus a colored bar showing what kinds of files use the space (games, videos, archives, apps and more).
- **Folders:** a clickable map of your folders. Bigger boxes mean bigger folders, and you click one to open it.
- **Apps:** installed programs sorted by how much space they really use.
- **Large files:** every file of 100 MB or more, with search and a copy-path button.
- **File types:** total space used by each file extension.

Everything runs on your PC. Nothing is uploaded, and there's nothing to install.

## How to use it

1. Download this repository: **Code → Download ZIP**, then extract it anywhere.
2. Double-click **`StorageViewer.cmd`**.
3. Wait 1–3 minutes while it scans. The report then opens in your browser.

Run `StorageViewer.cmd` again whenever you want fresh numbers. To view the last scan without rescanning, open `index.html`.

> **Windows protected your PC?** Windows shows this warning for scripts downloaded from the internet. Click **More info → Run anyway**. You can read [`scan.ps1`](scan.ps1) first; it only reads file sizes and the list of installed programs.

**Include protected folders:** right-click `StorageViewer.cmd` and choose **Run as administrator**. Without admin rights, a few system folders are skipped, and the report shows how many.

## Requirements

- Windows 10 or 11
- Windows PowerShell 5.1, which comes with Windows (PowerShell 7 also works)
- Any modern browser

## Options

From a PowerShell window in this folder:

```powershell
.\scan.ps1 -Path C:\ -Open           # scan only C:
.\scan.ps1 -Path D:\Games -Open      # scan one folder
.\scan.ps1 -MinBigMB 500             # list only files of 500 MB or more
.\scan.ps1 -Depth 7                  # keep more folder levels to click into (makes data.js bigger)
```

| Option | Default | What it does |
| --- | --- | --- |
| `-Path` | all fixed drives | Drives or folders to scan |
| `-Depth` | `5` | How many folder levels you can click into. Sizes always include everything inside. |
| `-Keep` | `60` | Most subfolders shown per folder. Smaller ones are grouped together. |
| `-MinBigMB` | `100` | Smallest size for the Large files list |
| `-Open` | off | Open the report when the scan finishes |

## How it works

- `scan.ps1` walks your drives with a small built-in C# helper, which makes it fast (about 1.3 million files in roughly 90 seconds on an SSD). It skips junctions and symbolic links so nothing is counted twice. It reads installed programs from the Windows Uninstall registry keys and measures each program's install folder.
- It writes the results to `data.js` next to the script.
- `index.html` reads `data.js` and draws the report. It loads nothing from the internet.

## Privacy

`data.js` contains your folder and file names. It's listed in `.gitignore` so you can't commit it by accident. Don't share it unless you mean to.

## Known limitations

- Microsoft Store apps aren't in the Apps list because Windows protects their folder. See **Settings → Apps → Installed apps** for those.
- Some Windows system files are hard-linked (for example in `C:\Windows\WinSxS`) and can be counted more than once, so totals can be a little higher than Windows reports.
- For apps that don't record an install folder, the size the installer reported is shown and labeled **reported**.

## License

[MIT](LICENSE)
