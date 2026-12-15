// Windows Disk Peek: scans drives and installed apps, then opens one self-contained HTML report.
// Nothing leaves the computer. Kept to C# 5 so the compiler that ships with Windows can build it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("Windows Disk Peek")]
[assembly: AssemblyProduct("Windows Disk Peek")]
[assembly: AssemblyDescription("See what's filling up your drives")]
[assembly: AssemblyCopyright("MIT License")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.6.2")]

static class Program {
    const string DataTag = "<script src=\"data.js\"></script>";

    const string Help = @"Windows Disk Peek

Double-click DiskPeek.exe to scan all fixed drives and open the report.

Options:
  -Path <folder> [...]  Drives or folders to scan (default: all fixed drives)
  -Depth <n>            Folder levels you can click into (default: 5)
  -Keep <n>             Most subfolders shown per folder (default: 60)
  -MinBigMB <n>         Smallest size for the Large files list (default: 100)
  -Out <file>           Where to save the report
                        (default: %LOCALAPPDATA%\WindowsDiskPeek\report.html)
  -NoOpen               Don't open the report when the scan finishes
  -Last                 Open the last report without scanning
  -Help                 Show this help";

    class UsageException : Exception { public UsageException(string m) : base(m) { } }

    class Options {
        public List<string> Paths = new List<string>();
        public int Depth = 5, Keep = 60, MinBigMB = 100;
        public string Out = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsDiskPeek", "report.html");
        public bool NoOpen, Last, Help;
    }

    [DllImport("kernel32.dll")]
    static extern uint GetConsoleProcessList(uint[] ids, uint count);

    // True when double-clicked: the console window is ours alone and closes when we exit.
    static bool OwnsConsole() { return GetConsoleProcessList(new uint[2], 2) == 1; }

    static int Main(string[] args) {
        int code = 1;
        // Extra stack, because the scanner recurses once per folder level.
        var t = new Thread(() => { code = Guarded(args); }, 64 * 1024 * 1024);
        t.Start();
        t.Join();
        return code;
    }

    static int Guarded(string[] args) {
        try {
            var o = Parse(args);
            if (o.Help) { Console.WriteLine(Help); Pause(); return 0; }
            if (o.Last) {
                if (!File.Exists(o.Out)) throw new UsageException("There's no report yet. Run DiskPeek.exe first.");
                Process.Start(o.Out);
                return 0;
            }
            Run(o);
            return 0;
        } catch (UsageException e) {
            Console.Error.WriteLine(e.Message);
        } catch (Exception e) {
            Console.Error.WriteLine();
            Console.Error.WriteLine("Something went wrong: " + e.Message);
        }
        Pause();
        return 1;
    }

    static void Pause() {
        if (!OwnsConsole() || Console.IsInputRedirected) return;
        Console.WriteLine();
        Console.WriteLine("Press any key to close this window.");
        Console.ReadKey(true);
    }

    static Options Parse(string[] args) {
        var o = new Options();
        for (int i = 0; i < args.Length; i++) {
            switch (args[i].ToLowerInvariant()) {
                case "-path":
                    int before = o.Paths.Count;
                    while (i + 1 < args.Length && !args[i + 1].StartsWith("-")) o.Paths.Add(CleanPath(args[++i]));
                    if (o.Paths.Count == before) throw new UsageException("-Path needs a drive or folder.");
                    break;
                case "-depth": o.Depth = Number(args, ref i, 0); break;
                case "-keep": o.Keep = Number(args, ref i, 1); break;
                case "-minbigmb": o.MinBigMB = Number(args, ref i, 1); break;
                case "-out":
                    if (++i >= args.Length) throw new UsageException("-Out needs a file name.");
                    o.Out = Path.GetFullPath(args[i]);
                    break;
                case "-open": break; // The default now; accepted so old scan.ps1 commands still work.
                case "-noopen": o.NoOpen = true; break;
                case "-last": o.Last = true; break;
                case "-help": case "--help": case "-h": case "-?": case "/?": o.Help = true; break;
                default: throw new UsageException("Unknown option: " + args[i] + Environment.NewLine + "Run DiskPeek.exe -Help to see the options.");
            }
        }
        return o;
    }

    static int Number(string[] args, ref int i, int min) {
        string name = args[i];
        int n;
        if (++i >= args.Length || !int.TryParse(args[i], out n) || n < min)
            throw new UsageException(name + " needs a whole number of " + min + " or more.");
        return n;
    }

    static string CleanPath(string p) {
        p = p.Trim('"', ' ');                  // "D:\My Games\" arrives with a stray quote
        if (p.EndsWith(":")) p += "\\";        // "C:" alone means the current folder on C:
        if (!Directory.Exists(p)) throw new UsageException("Folder not found: " + p);
        return Path.GetFullPath(p);
    }

    static List<DriveInfo> FixedDrives() {
        var list = new List<DriveInfo>();
        foreach (var d in DriveInfo.GetDrives())
            if (d.DriveType == DriveType.Fixed && d.IsReady) list.Add(d);
        return list;
    }

    static void Run(Options o) {
        Console.WriteLine();
        Console.WriteLine(" Windows Disk Peek");
        Console.WriteLine(" Scanning. A full scan usually takes 1-3 minutes...");
        Console.WriteLine(" Tip: right-click DiskPeek.exe and choose \"Run as administrator\" to include protected folders.");
        Console.WriteLine();

        if (o.Paths.Count == 0)
            foreach (var d in FixedDrives()) o.Paths.Add(d.Name);

        var sw = Stopwatch.StartNew();
        var scanner = new SvScanner();
        scanner.MaxDepth = o.Depth;
        scanner.MinBig = o.MinBigMB * 1024L * 1024;
        scanner.Progress = p => {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("    " + p);
            Console.ResetColor();
        };

        var trees = new StringBuilder("[");
        for (int i = 0; i < o.Paths.Count; i++) {
            Console.WriteLine("Scanning " + o.Paths[i] + " ...");
            var root = scanner.Scan(o.Paths[i], 0);
            if (i > 0) trees.Append(',');
            SvScanner.WriteNode(trees, root, o.Keep);
            Console.WriteLine("  {0:N1} GB in {1:N0} files ({2:N0}s so far)",
                root.Size / (1024.0 * 1024 * 1024), root.Files, sw.Elapsed.TotalSeconds);
        }
        trees.Append(']');

        Console.WriteLine("Reading installed apps ...");
        var json = new StringBuilder("{\"meta\":{\"scannedAt\":");
        SvScanner.Esc(json, DateTime.Now.ToString("s"));
        json.Append(",\"seconds\":").Append((long)Math.Round(sw.Elapsed.TotalSeconds));
        json.Append(",\"denied\":").Append(scanner.Denied);
        json.Append(",\"depth\":").Append(o.Depth);
        json.Append(",\"minBigMB\":").Append(o.MinBigMB);
        Field(json, "computer", Environment.MachineName);
        json.Append("},\"drives\":").Append(DrivesJson());
        json.Append(",\"apps\":").Append(AppsJson(scanner.DirSizes));
        json.Append(",\"big\":").Append(scanner.BigJson(500));
        json.Append(",\"ext\":").Append(scanner.ExtJson());
        json.Append(",\"trees\":").Append(trees).Append('}');

        Directory.CreateDirectory(Path.GetDirectoryName(o.Out));
        File.WriteAllText(o.Out, BuildReport(json.ToString()), new UTF8Encoding(false));
        Console.WriteLine("Done in {0:N0}s. {1} folders could not be read (permissions).", sw.Elapsed.TotalSeconds, scanner.Denied);
        Console.WriteLine("Report: " + o.Out);

        if (!o.NoOpen) Process.Start(o.Out);
    }

    // Puts the scan data into the embedded index.html so the report is a single file.
    static string BuildReport(string json) {
        string html;
        using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("index.html")))
            html = r.ReadToEnd();
        int at = html.IndexOf(DataTag, StringComparison.Ordinal);
        if (at < 0) throw new InvalidOperationException("index.html has no data.js script tag.");
        return html.Substring(0, at) + "<script>window.STORAGE_DATA = " + json + ";</script>" + html.Substring(at + DataTag.Length);
    }

    static void Field(StringBuilder sb, string name, string value) {
        sb.Append(",\"").Append(name).Append("\":");
        SvScanner.Esc(sb, value);
    }

    static string DrivesJson() {
        var sb = new StringBuilder("[");
        foreach (var d in FixedDrives()) {
            if (sb.Length > 1) sb.Append(',');
            sb.Append("{\"size\":").Append(d.TotalSize).Append(",\"free\":").Append(d.TotalFreeSpace);
            Field(sb, "id", d.Name.TrimEnd('\\'));
            Field(sb, "label", d.VolumeLabel);
            sb.Append('}');
        }
        return sb.Append(']').ToString();
    }

    // Classic desktop apps, from the Uninstall registry keys.
    static string AppsJson(Dictionary<string, long> dirSizes) {
        const string uninstall = @"Microsoft\Windows\CurrentVersion\Uninstall";
        var sb = new StringBuilder("[");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ReadApps(sb, seen, dirSizes, Registry.LocalMachine, @"SOFTWARE\" + uninstall);
        ReadApps(sb, seen, dirSizes, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\" + uninstall);
        ReadApps(sb, seen, dirSizes, Registry.CurrentUser, @"SOFTWARE\" + uninstall);
        return sb.Append(']').ToString();
    }

    static void ReadApps(StringBuilder sb, HashSet<string> seen, Dictionary<string, long> dirSizes, RegistryKey hive, string path) {
        using (var root = hive.OpenSubKey(path)) {
            if (root == null) return;
            foreach (string sub in root.GetSubKeyNames()) {
                try {
                    using (var k = root.OpenSubKey(sub))
                        if (k != null) AddApp(sb, seen, dirSizes, k);
                } catch (System.Security.SecurityException) {
                } catch (UnauthorizedAccessException) {
                } catch (IOException) { } // Unreadable or just-removed entry: skip it.
            }
        }
    }

    static string Text(RegistryKey k, string name) { return Convert.ToString(k.GetValue(name)) ?? ""; }

    static void AddApp(StringBuilder sb, HashSet<string> seen, Dictionary<string, long> dirSizes, RegistryKey k) {
        string name = Text(k, "DisplayName"), version = Text(k, "DisplayVersion");
        if (name == "" || Text(k, "SystemComponent") == "1" || Text(k, "ParentKeyName") != "") return;
        if (!seen.Add(name + "|" + version)) return;

        string loc = Text(k, "InstallLocation").Trim('"', ' ').TrimEnd('\\');
        if (loc == "") loc = FolderFromIcon(Text(k, "DisplayIcon"));

        long size = 0, reported;
        string source = "unknown";
        if (loc != "" && dirSizes.TryGetValue(loc, out size) && size > 0) source = "measured";
        else if (long.TryParse(Text(k, "EstimatedSize"), out reported) && reported > 0) { size = reported * 1024; source = "reported"; }

        if (sb.Length > 1) sb.Append(',');
        sb.Append("{\"s\":").Append(size);
        Field(sb, "n", name);
        Field(sb, "pub", Text(k, "Publisher"));
        Field(sb, "v", version);
        Field(sb, "dt", Text(k, "InstallDate"));
        Field(sb, "loc", loc);
        Field(sb, "src", source);
        sb.Append('}');
    }

    // Apps that don't record an install folder: guess it from where their icon lives.
    static string FolderFromIcon(string displayIcon) {
        string icon = displayIcon.Split(',')[0].Trim('"', ' ');
        if (icon.Length < 4 || !char.IsLetter(icon[0]) || icon[1] != ':' || icon[2] != '\\') return "";
        if (icon.Substring(1).StartsWith(@":\Windows\", StringComparison.OrdinalIgnoreCase)) return "";
        try {
            string dir = Path.GetDirectoryName(icon) ?? "";
            if (Path.GetFileName(dir).Equals("bin", StringComparison.OrdinalIgnoreCase)) dir = Path.GetDirectoryName(dir) ?? "";
            return dir;
        } catch (ArgumentException) { return ""; }
    }
}
