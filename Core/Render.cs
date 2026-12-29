using System.Text;
using System.Text.RegularExpressions;
using System.Net;
namespace PasteLens;

public enum Target { Plain, Word, Excel, WhatsApp, Markdown, Original }
public record Payload(string Text, string? Html, List<string> Notes);
public static class Writer
{
    static readonly Regex Parts = new(@"`([^`]+)`|\*\*([^*]+)\*\*|__([^_]+)__|~~([^~]+)~~|\*([^*]+)\*|\[([^\]]+)\]\((https?://[^()\s]+)\)", RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static string H(string s) => WebUtility.HtmlEncode(s);
    static string Inline(string s, Target mode)
    {
        bool html = mode == Target.Word, chat = mode == Target.WhatsApp;
        var result = new StringBuilder();
        int pos = 0;
        string Raw(string x) => html ? H(x) : x;
        foreach (Match m in Parts.Matches(s))
        {
            result.Append(Raw(s[pos..m.Index]));
            pos = m.Index + m.Length;
            var g = m.Groups;
            if (g[6].Success)
            {
                string url = g[7].Value, label = g[6].Value;
                if (html && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.UserInfo == "" && uri.Host.Length > 0)
                    result.Append($"<a href=\"{H(url)}\">{H(label)}</a>");
                else result.Append(Raw(label + " (" + url + ")"));
                continue;
            }
            int k = Enumerable.Range(1, 5).First(i => g[i].Success);
            var (tag, token) = k switch { 1 => ("code", "`"), 4 => ("s", "~"), 5 => ("em", "_"), _ => ("strong", "*") };
            string value = g[k].Value;
            bool embedded = k != 1 && ((m.Index > 0 && char.IsLetterOrDigit(s[m.Index - 1])) ||
                (pos < s.Length && char.IsLetterOrDigit(s[pos])));
            if (value.Trim() != value || embedded || (m.Index > 0 && s[m.Index - 1] == '\\')) result.Append(Raw(m.Value));
            else result.Append(html ? $"<{tag}>{H(value)}</{tag}>" : chat ? token + value + token : value);
        }
        return result.Append(Raw(s[pos..])).ToString();
    }
    static string SafeCell(string s)
    {
        if (s.Length > 32766 || s.Any(char.IsControl)) throw new ArgumentException("Excel cell too long or contains control characters. Use Original.");
        return s.Length == 0 ? "" : "'" + s;
    }
    static string Table(Grid g, Target mode)
    {
        string Value(string x) => mode == Target.Excel ? (g.Markdown ? x.Replace("\\|", "|") : x) : g.Markdown ? Inline(x.Replace("\\|", "|"), mode) : mode == Target.Word ? H(x) : x;
        if (mode == Target.Word)
        {
            var sb = new StringBuilder("<table border=\"1\" cellspacing=\"0\" cellpadding=\"5\">");
            for (int i = 0; i < g.Rows.Length; i++)
            {
                var tag = g.Header && i == 0 ? "th" : "td";
                sb.Append("<tr>");
                foreach (var x in g.Rows[i]) sb.Append($"<{tag} style=\"white-space:pre-wrap\">{Value(x)}</{tag}>");
                sb.Append("</tr>");
            }
            return sb.Append("</table>").ToString();
        }
        if (mode == Target.Excel) return string.Join("\n", g.Rows.Select(row => string.Join("\t", row.Select(x => SafeCell(Value(x))))));
        var rows = g.Rows.Select(row => row.Select(Value).ToArray()).ToArray();
        var widths = rows[0].Select((_, c) => Math.Min(32, rows.Max(r => r[c].Length))).ToArray();
        var body = string.Join("\n", rows.Select(row => string.Join(" | ", row.Select((x, i) => i == row.Length - 1 ? x : x.PadRight(widths[i])))));
        return mode == Target.WhatsApp ? Fence(body) : body;
    }
    static string Fence(string s) => s.Contains("```") ? s : "```\n" + s + "\n```";
    static string Format(Block block, Target mode)
    {
        if (block is Grid grid) return Table(grid, mode);
        if (block is Code code) return mode switch
        {
            Target.Word => "<pre>" + H(code.Text) + "</pre>",
            Target.WhatsApp => Fence(code.Text),
            _ => code.Text
        };
        var l = (Line)block;
        string value = Inline(l.Text, mode);
        string prefix = l.Marker == "" ? "" : l.Marker.Length == 1 ? (mode == Target.WhatsApp ? "- " : "• ") : l.Marker + " ";
        if (mode == Target.Word)
        {
            if (l.Level > 0) return $"<h{l.Level} style=\"font-size:{new[] { 0, 24, 20, 17, 15, 13, 12 }[l.Level]}pt\">{value}</h{l.Level}>";
            return $"<p style=\"margin:0;white-space:pre-wrap\">{prefix}{(value == "" ? "&nbsp;" : value)}</p>";
        }
        if (l.Level > 0 && mode == Target.WhatsApp) return "*" + Inline(l.Text, Target.Plain) + "*";
        return prefix + value;
    }
    static string Rich(List<Block> blocks)
    {
        var result = new StringBuilder();
        string? list = null;
        foreach (var b in blocks)
        {
            if (b is Line { Marker.Length: > 0 } l)
            {
                bool numbered = l.Marker.Length > 1;
                string tag = numbered ? "ol" : "ul";
                if (list != tag)
                {
                    if (list != null) result.Append($"</{list}>");
                    result.Append($"<{tag}>");
                    list = tag;
                }
                var value = numbered ? $" value=\"{l.Marker[..^1]}\"" : "";
                result.Append($"<li{value}>{Inline(l.Text, Target.Word)}</li>");
            }
            else
            {
                if (list != null) result.Append($"</{list}>");
                list = null;
                result.Append(Format(b, Target.Word));
            }
        }
        if (list != null) result.Append($"</{list}>");
        return result.ToString();
    }
    public static Payload Make(string s, Target target, bool infer = true)
    {
        var doc = Reader.Read(s, infer);
        if (target is Target.Original or Target.Markdown) return new(s, null, []);
        var notes = doc.Notes;
        if (target == Target.Excel) notes.Add("Text-only cells. Leading apostrophes may be visible.");
        if (target == Target.WhatsApp) notes.Add("Chat formatting depends on client. Wide tables may wrap.");
        string Text(Block b)
        {
            if (target == Target.Excel && b is not Grid)
                return string.Join("\n", (b is Line { Level: 0, Marker: "" } raw ? raw.Text : Format(b, Target.Plain)).Split('\n').Select(row => string.Join("\t", row.Split('\t').Select(SafeCell))));
            return Format(b, target == Target.Word ? Target.Plain : target);
        }
        var text = string.Join("\n", doc.Blocks.Select(Text)).ReplaceLineEndings("\r\n");
        var html = target == Target.Word ? Rich(doc.Blocks) : null;
        return new(text, html, notes);
    }
    public static string ClipboardHtml(string fragment)
    {
        const string template = "Version:1.0\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
        const string start = "<html><body><!--StartFragment-->", end = "<!--EndFragment--></body></html>";
        int h = string.Format(template, 0, 0, 0, 0).Length, f = h + start.Length, z = f + Encoding.UTF8.GetByteCount(fragment);
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, template, h, z + end.Length, f, z) + start + fragment + end;
    }
}
