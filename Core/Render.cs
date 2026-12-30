using System.Text;
namespace PasteLens;

public enum Target { Plain, Word, Excel, WhatsApp, Markdown, Original }
public record Payload(string Text, string? Html, List<string> Notes, string? SpreadsheetXml = null);
public static partial class Writer
{
    static string Table(Grid g, Target mode)
    {
        string Value(string x) => g.Markdown ? Inline(x.Replace("\\|", "|"), mode == Target.WhatsApp ? Target.Plain : mode) : mode == Target.Word ? H(x) : x;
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
        var rows = g.Rows.Select(row => row.Select(Value).ToArray()).ToArray();
        var body = Columns.Align(rows);
        return mode == Target.WhatsApp ? Fence(body) : body;
    }
    // Used only for explicit AI preview. Rows were obtained by slicing source text.
    public static Payload RenderTableSuggestion(string[][] rows, Target target, bool header)
    {
        var grid = new Grid(rows, header, false, false);
        var notes = new List<string> { header ? "AI suggestion. First row is a header." : "AI suggestion. All rows are data." };
        return target switch
        {
            Target.Word => new(Table(grid, Target.Plain).ReplaceLineEndings("\r\n"), Table(grid, Target.Word), notes),
            Target.Excel => Spreadsheet.Structured(new([grid], notes, false)),
            Target.Markdown => new(MarkdownSource.SuggestedTable(rows, header).ReplaceLineEndings("\r\n"), null, notes),
            _ => throw new ArgumentException("This profile does not support table suggestions.")
        };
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
        return new string(' ', l.Indent) + prefix + value;
    }
    static string Rich(List<Block> blocks)
    {
        var result = new StringBuilder();
        var lists = new Stack<(int Indent, string Tag)>();
        void Close()
        {
            var (_, tag) = lists.Pop();
            result.Append("</li></").Append(tag).Append('>');
        }
        foreach (var b in blocks)
        {
            if (b is not Line { Marker.Length: > 0 } l)
            {
                while (lists.Count > 0) Close();
                result.Append(Format(b, Target.Word));
                continue;
            }
            bool numbered = l.Marker.Length > 1;
            string tag = numbered ? "ol" : "ul";
            while (lists.Count > 0 && lists.Peek().Indent > l.Indent) Close();
            if (lists.Count > 0 && lists.Peek().Indent == l.Indent && lists.Peek().Tag != tag) Close();
            if (lists.Count == 0 || lists.Peek().Indent < l.Indent)
            {
                result.Append('<').Append(tag).Append('>');
                lists.Push((l.Indent, tag));
            }
            else result.Append("</li>");
            result.Append("<li");
            if (numbered) result.Append(" value=\"").Append(l.Marker.AsSpan(0, l.Marker.Length - 1)).Append('"');
            result.Append('>').Append(Inline(l.Text, Target.Word));
        }
        while (lists.Count > 0) Close();
        return result.ToString();
    }
    public static Payload Make(string s, Target target, bool infer = true)
    {
        if (target == Target.Markdown) return MarkdownSource.FromText(s, infer);
        if (target == Target.Original)
        {
            Reader.Validate(s);
            return new(s, null, []);
        }
        return Build(s, target, infer, false)!;
    }

    internal static Payload? Build(string source, Target target, bool infer, bool automatic)
    {
        var notes = new List<string>();
        string clean = Reader.Clean(source, notes);
        if (target == Target.Excel && clean.Contains('\t'))
        {
            // TSV wins over heading/list/fence syntax, even for a single row.
            return Spreadsheet.Literal(clean, notes);
        }

        var doc = Reader.Parse(clean, infer, notes);
        notes = doc.Notes;
        bool hasGrid = doc.Blocks.Any(b => b is Grid);
        if (target == Target.Excel)
        {
            if (!hasGrid || automatic && doc.NeedsReview)
            {
                if (automatic && !Spreadsheet.NeedsText(clean)) return null;
                return Spreadsheet.Literal(clean, notes);
            }
            return Spreadsheet.Structured(doc);
        }
        if (automatic && doc.NeedsReview) return null;
        if (target == Target.WhatsApp) notes.Add("Some chat marks may stay visible on Windows. Wide tables can wrap.");
        string Text(Block b) => Format(b, target == Target.Word ? Target.Plain : target);
        string text = string.Join("\n", doc.Blocks.Select(Text)).ReplaceLineEndings("\r\n");
        bool semantic = target == Target.Word && (hasGrid || doc.Blocks.Any(b => b is Line { Marker.Length: > 0 }));
        if (automatic && (string.IsNullOrWhiteSpace(text) || !semantic && text == clean.ReplaceLineEndings("\r\n"))) return null;
        var html = target == Target.Word ? Rich(doc.Blocks).ReplaceLineEndings("\r\n") : null;
        return new(text, html, notes);
    }
    public static string ClipboardHtml(string fragment)
    {
        const string template = "Version:1.0\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
        const string start = "<html><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=utf-8\" /></head><body><!--StartFragment-->";
        const string end = "<!--EndFragment--></body></html>";
        string Header(int a, int b, int x, int y) => string.Format(System.Globalization.CultureInfo.InvariantCulture, template, a, b, x, y);
        // The four offsets address the UTF-8 block, excluding any native trailing NUL.
        int h = Encoding.UTF8.GetByteCount(Header(0, 0, 0, 0));
        int f = h + Encoding.UTF8.GetByteCount(start);
        int z = f + Encoding.UTF8.GetByteCount(fragment);
        return Header(h, z + Encoding.UTF8.GetByteCount(end), f, z) + start + fragment + end;
    }
}
