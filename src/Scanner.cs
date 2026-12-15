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
            // '<' is escaped so a name containing "</script>" can't break out of the report page.
            else if (ch < 0x20 || ch == '<' || ch == '\u2028' || ch == '\u2029') sb.AppendFormat("\\u{0:x4}", (int)ch);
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
