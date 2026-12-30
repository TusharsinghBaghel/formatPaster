using System.Globalization;
using System.Text;

namespace PasteLens;

public static partial class MarkdownSource
{
    public const int MaxHtmlBytes = 800000;
    static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static string? TryFragment(ReadOnlySpan<byte> data)
    {
        if (data.Length is 0 or > MaxHtmlBytes) return null;
        int headerEnd = data[..Math.Min(data.Length, 2048)].IndexOf((byte)'<');
        if (headerEnd < 0) return null;
        var header = Encoding.ASCII.GetString(data[..headerEnd]);
        int Offset(string key)
        {
            int value = -1;
            foreach (var line in header.AsSpan().EnumerateLines())
            {
                if (!line.StartsWith(key, StringComparison.OrdinalIgnoreCase)) continue;
                if (value >= 0 || !int.TryParse(line[key.Length..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value))
                    return -1;
            }
            return value;
        }
        int start = Offset("StartFragment:"), end = Offset("EndFragment:");
        int html = Offset("StartHTML:"), htmlEnd = Offset("EndHTML:");
        if (start < headerEnd || end <= start || end > data.Length ||
            html >= 0 && (html < headerEnd || html > start) || htmlEnd >= 0 && (htmlEnd < end || htmlEnd > data.Length)) return null;
        var open = "<!--StartFragment-->"u8;
        var close = "<!--EndFragment-->"u8;
        int marker = data.IndexOf(open);
        if (marker >= 0 && (start != marker + open.Length || !data[end..].StartsWith(close))) return null;
        var bytes = data[start..end];
        if (bytes.Contains((byte)0)) return null;
        try { return StrictUtf8.GetString(bytes); }
        catch (DecoderFallbackException) { return null; }
    }

    static Payload Output(string text, List<string> notes) => new(text.ReplaceLineEndings("\r\n"), null, notes);
    static string Escape(string text)
    {
        var b = new StringBuilder();
        foreach (char c in text)
        {
            if (@"\`*_~[]<>#|!&".Contains(c)) b.Append('\\');
            b.Append(c);
        }
        // Prevent a literal line from becoming a list, quotation or thematic break.
        string escaped = b.ToString();
        if (escaped.StartsWith("- ", StringComparison.Ordinal) || escaped.StartsWith("+ ", StringComparison.Ordinal) ||
            escaped.StartsWith("---", StringComparison.Ordinal) || escaped.StartsWith("===", StringComparison.Ordinal))
            return "\\" + escaped;
        int i = 0;
        while (i < escaped.Length && char.IsAsciiDigit(escaped[i])) i++;
        return i > 0 && i + 1 < escaped.Length && escaped[i] is '.' or ')' && escaped[i + 1] == ' '
            ? escaped.Insert(i, "\\") : escaped;
    }

    static string CodeFence(string text, bool inline = false)
    {
        int max = 0, run = 0;
        foreach (char c in text)
        {
            run = c == '`' ? run + 1 : 0;
            max = Math.Max(max, run);
        }
        string fence = new('`', Math.Max(inline ? 1 : 3, max + 1));
        if (!inline) return fence + "\n" + text + "\n" + fence;
        bool pad = text.StartsWith('`') || text.EndsWith('`') ||
            (text.StartsWith(' ') || text.EndsWith(' ')) && text.AsSpan().ContainsAnyExcept(' ');
        return fence + (pad ? " " : "") + text + (pad ? " " : "") + fence;
    }

    static string Table(string[][] rows, bool header)
    {
        if (rows.Length == 0 || rows[0].Length == 0 || rows[0].Length > 128 ||
            rows.Length * rows[0].Length > 20000 || rows.Any(r => r.Length != rows[0].Length))
            throw new ArgumentException("Table needs up to 128 columns and 20,000 rectangular cells.");
        var b = new StringBuilder();
        void Row(IEnumerable<string> fields) => b.Append("| ").AppendJoin(" | ", fields).Append(" |\n");
        Row(header ? rows[0] : Enumerable.Repeat("", rows[0].Length));
        Row(Enumerable.Repeat("---", rows[0].Length));
        for (int r = header ? 1 : 0; r < rows.Length; r++) Row(rows[r]);
        return b.ToString().TrimEnd('\n');
    }

    internal static string SuggestedTable(string[][] rows, bool header) =>
        Table(rows.Select(row => row.Select(Escape).ToArray()).ToArray(), header);

    static string LiteralCell(string value, List<string> notes, bool quoted = false)
    {
        // Markdown tables cannot contain physical newlines or guarantee tabs.
        if (quoted) value = value.Replace("\\", "\\\\");
        if (value.Contains('\t')) notes.Add("Embedded tabs are shown as \\t in Markdown tables.");
        return string.Join("<br>", value.Replace("\t", "\\t").Split('\n').Select(Escape));
    }

    public static Payload FromText(string text, bool infer)
    {
        var notes = new List<string>();
        string clean = Reader.Clean(text, notes);
        var shape = QuotedTsv.Read(clean, out var quoted);
        if (shape == QuoteShape.Rectangular)
            return Output(Table(quoted.Select(row => row.Select(v => LiteralCell(v, notes, true)).ToArray()).ToArray(), true), notes.Distinct().ToList());
        if (shape == QuoteShape.Unclear)
        {
            notes.Add("Unclear quoted fields preserved as text.");
            return Output(CodeFence(clean), notes);
        }
        var doc = Reader.Parse(clean, infer, notes);
        // Preserve existing Markdown and prose byte-for-byte at the Unicode layer.
        // Recognize a standalone external grid without recoding surrounding Markdown.
        var nonempty = doc.Blocks.Where(b => b is not Line { Text.Length: 0 }).ToArray();
        if (nonempty is [Grid { Markdown: false } grid] && (grid.Header || clean.Contains('\t') || grid.Inferred && infer))
            return Output(Table(grid.Rows.Select(row => row.Select(v => LiteralCell(v, notes)).ToArray()).ToArray(), true), doc.Notes);
        if (doc.NeedsReview && doc.Notes.Any(n => n.Contains("kept", StringComparison.OrdinalIgnoreCase)))
            return Output(CodeFence(clean), doc.Notes);
        return new(text, null, doc.Notes);
    }

    public static Payload? FromClipboard(Clip clip, bool infer)
    {
        if (clip.IncomingHtml is { } data && TryFragment(data) is { } html && TryConvertHtml(html) is { } markdown)
            return Output(markdown, []);
        if (clip.IncomingHtml != null || clip.Formats.Contains(" + HTML", StringComparison.Ordinal) ||
            clip.Formats.Contains(" + RTF", StringComparison.Ordinal))
        {
            if (clip.Text.Length == 0) return null;
            var notes = new List<string> { "Rich formatting could not be converted. Copied text shown in a code block." };
            return Output(CodeFence(Reader.Clean(clip.Text, notes)), notes);
        }
        return FromText(clip.Text, infer);
    }
}
