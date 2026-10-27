<#
.SYNOPSIS
  Scans drives and installed apps, then writes data.js for index.html.
.DESCRIPTION
  Most people should just double-click StorageViewer.cmd instead.
  Nothing leaves your computer: results are written to data.js next to this script.
.EXAMPLE
  .\scan.ps1                      # all fixed drives
  .\scan.ps1 -Path C:\ -Open      # just C:, then open the viewer
#>
param(
    [string[]]$Path,
    [int]$Depth = 5,          # folder levels kept for drill-down (sizes are always full)
    [int]$Keep = 60,          # max subfolders kept per folder; the rest are grouped
    [int]$MinBigMB = 100,     # files at least this big go in the "Large files" list
    [switch]$Open
)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = Join-Path $here 'data.js'

if (-not $Path) {
    $Path = Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3" | ForEach-Object { $_.DeviceID + '\' }
}

Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;

public class SvNode {
    public string Name; public long Size; public long Files; public long Dirs;
    public List<SvNode> Children;
}

public class SvScanner {
    public int MaxDepth = 5;
    public long MinBig = 100L * 1024 * 1024;
    public int Denied = 0;
    public List<KeyValuePair<string, long>> Big = new List<KeyValuePair<string, long>>();
    public Dictionary<string, long[]> Ext = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, long> DirSizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    public Action<string> Progress;

    public SvNode Scan(string path, int depth) {
        var di = new DirectoryInfo(path);
        if (depth == 1 && Progress != null) Progress(di.FullName);
        var node = new SvNode();
        node.Name = depth == 0 ? di.FullName : di.Name;
        try {
            foreach (var f in di.EnumerateFiles()) {
                long len;
                string ext;
                try { len = f.Length; ext = f.Extension; } catch { continue; }
                if (ext.Length < 2 || ext.Length > 12) ext = "(none)";
                node.Size += len; node.Files++;
                long[] e;
                if (!Ext.TryGetValue(ext, out e)) { e = new long[2]; Ext[ext] = e; }
                e[0] += len; e[1]++;
                if (len >= MinBig) Big.Add(new KeyValuePair<string, long>(f.FullName, len));
            }
        } catch { Denied++; }
        List<SvNode> kids = depth < MaxDepth ? new List<SvNode>() : null;
        try {
            foreach (var d in di.EnumerateDirectories()) {
                // Skip junctions/symlinks so nothing is counted twice.
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                var c = Scan(d.FullName, depth + 1);
                node.Size += c.Size; node.Files += c.Files; node.Dirs += 1 + c.Dirs;
                if (kids != null) kids.Add(c);
            }
        } catch { Denied++; }
        node.Children = kids;
        DirSizes[di.FullName.TrimEnd('\\')] = node.Size;
        return node;
    }

    public static void Esc(StringBuilder sb, string s) {
        sb.Append('"');
        foreach (char ch in s) {
            if (ch == '"') sb.Append("\\\"");
            else if (ch == '\\') sb.Append("\\\\");
            else if (ch < 0x20 || ch == '\u2028' || ch == '\u2029') sb.AppendFormat("\\u{0:x4}", (int)ch);
            else sb.Append(ch);
        }
        sb.Append('"');
    }

    public static void WriteNode(StringBuilder sb, SvNode n, int keep) {
        sb.Append("{\"n\":"); Esc(sb, n.Name);
        sb.Append(",\"s\":").Append(n.Size).Append(",\"f\":").Append(n.Files).Append(",\"d\":").Append(n.Dirs);
        if (n.Children != null && n.Children.Count > 0) {
            n.Children.Sort((a, b) => b.Size.CompareTo(a.Size));
            sb.Append(",\"c\":[");
            int cnt = Math.Min(keep, n.Children.Count);
            for (int i = 0; i < cnt; i++) { if (i > 0) sb.Append(','); WriteNode(sb, n.Children[i], keep); }
            if (n.Children.Count > keep) {
                long rs = 0, rf = 0;
                for (int i = keep; i < n.Children.Count; i++) { rs += n.Children[i].Size; rf += n.Children[i].Files; }
                sb.Append(",{\"n\":"); Esc(sb, "(" + (n.Children.Count - keep) + " smaller folders)");
                sb.Append(",\"s\":").Append(rs).Append(",\"f\":").Append(rf).Append(",\"o\":1}");
            }
            sb.Append(']');
        }
        sb.Append('}');
    }

    public string BigJson(int max) {
        Big.Sort((a, b) => b.Value.CompareTo(a.Value));
        var sb = new StringBuilder("[");
        for (int i = 0; i < Math.Min(max, Big.Count); i++) {
            if (i > 0) sb.Append(',');
            sb.Append("{\"p\":"); Esc(sb, Big[i].Key); sb.Append(",\"s\":").Append(Big[i].Value).Append('}');
        }
        return sb.Append(']').ToString();
    }

    public string ExtJson() {
        var sb = new StringBuilder("[");
        bool first = true;
        foreach (var kv in Ext) {
            if (!first) sb.Append(',');
            first = false;
            sb.Append("{\"e\":"); Esc(sb, kv.Key.ToLowerInvariant());
            sb.Append(",\"s\":").Append(kv.Value[0]).Append(",\"f\":").Append(kv.Value[1]).Append('}');
        }
        return sb.Append(']').ToString();
    }
}
'@

$sw = [Diagnostics.Stopwatch]::StartNew()
$scanner = New-Object SvScanner
$scanner.MaxDepth = $Depth
$scanner.MinBig = [long]$MinBigMB * 1MB
$scanner.Progress = [Action[string]] { param($p) Write-Host "    $p" -ForegroundColor DarkGray }

$treeJson = New-Object System.Text.StringBuilder
[void]$treeJson.Append('[')
$first = $true
foreach ($p in $Path) {
    Write-Host "Scanning $p ..."
    $root = $scanner.Scan($p, 0)
    if (-not $first) { [void]$treeJson.Append(',') }
    $first = $false
    [SvScanner]::WriteNode($treeJson, $root, $Keep)
    Write-Host ("  {0:N1} GB in {1:N0} files ({2:N0}s so far)" -f ($root.Size / 1GB), $root.Files, $sw.Elapsed.TotalSeconds)
}
[void]$treeJson.Append(']')

# Installed apps (classic desktop apps from the Uninstall registry keys).
Write-Host "Reading installed apps ..."
$keys = @(
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
    'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
    'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'
)
$seen = @{}
$apps = foreach ($a in (Get-ItemProperty $keys -ErrorAction SilentlyContinue)) {
    if (-not $a.DisplayName -or $a.SystemComponent -eq 1 -or $a.ParentKeyName) { continue }
    $id = "$($a.DisplayName)|$($a.DisplayVersion)"
    if ($seen[$id]) { continue }
    $seen[$id] = $true

    $loc = "$($a.InstallLocation)".Trim('"', ' ').TrimEnd('\')
    if (-not $loc -and $a.DisplayIcon) {
        $icon = ("$($a.DisplayIcon)" -split ',')[0].Trim('"', ' ')
        if ($icon -match '^[A-Za-z]:\\' -and $icon -notmatch '^[A-Za-z]:\\Windows\\') {
            $loc = Split-Path -Parent $icon
            if ((Split-Path -Leaf $loc) -eq 'bin') { $loc = Split-Path -Parent $loc }
        }
    }
    $measured = 0L
    if ($loc -and $scanner.DirSizes.ContainsKey($loc)) { $measured = $scanner.DirSizes[$loc] }
    $reported = if ($a.EstimatedSize) { [long]$a.EstimatedSize * 1KB } else { 0L }

    [pscustomobject]@{
        n   = "$($a.DisplayName)"
        pub = "$($a.Publisher)"
        v   = "$($a.DisplayVersion)"
        dt  = "$($a.InstallDate)"
        loc = $loc
        s   = if ($measured -gt 0) { $measured } else { $reported }
        src = if ($measured -gt 0) { 'measured' } elseif ($reported -gt 0) { 'reported' } else { 'unknown' }
    }
}

$drives = foreach ($d in (Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3")) {
    [pscustomobject]@{ id = $d.DeviceID; label = "$($d.VolumeName)"; size = [long]$d.Size; free = [long]$d.FreeSpace }
}

$meta = [pscustomobject]@{
    scannedAt = (Get-Date).ToString('s')
    seconds   = [math]::Round($sw.Elapsed.TotalSeconds)
    denied    = $scanner.Denied
    depth     = $Depth
    minBigMB  = $MinBigMB
    computer  = $env:COMPUTERNAME
}

$json = '{"meta":' + (ConvertTo-Json -InputObject $meta -Compress) +
        ',"drives":' + (ConvertTo-Json -InputObject @($drives) -Compress) +
        ',"apps":' + (ConvertTo-Json -InputObject @($apps) -Compress) +
        ',"big":' + $scanner.BigJson(500) +
        ',"ext":' + $scanner.ExtJson() +
        ',"trees":' + $treeJson.ToString() + '}'

[IO.File]::WriteAllText($out, "window.STORAGE_DATA = $json;", (New-Object Text.UTF8Encoding $false))
Write-Host ("Done in {0:N0}s. {1} folders could not be read (permissions). Wrote {2}" -f $sw.Elapsed.TotalSeconds, $scanner.Denied, $out)

if ($Open) { Start-Process (Join-Path $here 'index.html') }
