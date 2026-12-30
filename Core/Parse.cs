using System.Text.RegularExpressions;

namespace PasteLens;

public abstract record Block;
public record Line(string Text, int Level = 0, string Marker = "", int Indent = 0, string? Source = null) : Block;
public record Code(string Text) : Block;
public record Grid(string[][] Rows, bool Header, bool Markdown, bool Inferred) : Block;
public record Document(List<Block> Blocks, List<string> Notes, bool NeedsReview);
public static class Reader
{
    const RegexOptions Options = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;
    static readonly Regex Gaps = new(" {2,}", Options);
    static readonly Regex Rule = new(@"^:?(?:-+|=+|─+|━+|═+):?$", Options);
    static readonly Regex Border = new(@"^[+┌└├╔╚╠╭╰┣┏┗╞╟][─━═=+┼┬┴╦╩╬╋┳┻╪╫:-]+[+┐┘┤╗╝╣╮╯┫┓┛╡╢]$", Options);
    static readonly Regex Prefix = new(@"^( {0,24})(#{1,6}|[-+*]|[0-9]{1,6}[.)]) +(.+)$", Options);
    static readonly Regex Ansi = new(@"\x1b\[[0-9;]*m", Options);
    static readonly Regex OpaqueBlock = new(
        @"^(?:\{\\rtf[0-9]*\b|<!--|<\?xml\b|<!doctype\b|</?(?:html|head|body|div|table|tbody|thead|tfoot|tr|th|td|svg|script|style|iframe|object|pre|textarea|form|article|section|a|p|img|ul|ol|li)(?:[ \t/>]|$))",
        Options | RegexOptions.IgnoreCase);

    static bool Fence(string t) => t.StartsWith("```", StringComparison.Ordinal) || t.StartsWith("~~~", StringComparison.Ordinal);
    static string Heading(string value)
    {
        string title = value.TrimEnd();
        int end = title.Length;
        while (end > 0 && title[end - 1] == '#') end--;
        return end > 0 && end < title.Length && title[end - 1] == ' ' ? title[..end].TrimEnd() : title;
    }

    static string[] Pipes(string s, char separator, bool markdownSyntax = true)
    {
        var cells = new List<string>();
        int start = s.StartsWith(separator) ? 1 : 0;
        int codeTicks = 0;
        for (int j = start; j < s.Length; j++)
        {
            if (markdownSyntax && s[j] == '\\' && j + 1 < s.Length) { j++; continue; }
            if (markdownSyntax && s[j] == '`')
            {
                int first = j;
                while (j + 1 < s.Length && s[j + 1] == '`') j++;
                int length = j - first + 1;
                if (codeTicks == 0) codeTicks = length;
                else if (codeTicks == length) codeTicks = 0;
                continue;
            }
            if (codeTicks == 0 && s[j] == separator)
            {
                if (cells.Count >= 128) return [];
                cells.Add(s[start..j].Trim(' '));
                start = j + 1;
            }
        }
        if (codeTicks != 0) return [];
        if (start < s.Length) cells.Add(s[start..].Trim(' '));
        return cells.ToArray();
    }
    public const int MaxInput = 200000;
    internal static void Validate(string source)
    {
        if (source.Length > MaxInput || source.Contains('\0')) throw new ArgumentException("Use up to 200,000 characters without NUL.");
        int lines = 1;
        for (int i = 0; i < source.Length; i++)
        {
            char ch = source[i];
            if (char.IsSurrogate(ch))
            {
                if (!char.IsSurrogatePair(source, i)) throw new ArgumentException("Input contains incomplete Unicode.");
                i++;
            }
            else if (ch is '\n' or '\r' or '\f' or '\u0085' or '\u2028' or '\u2029')
            {
                if (ch == '\r' && i + 1 < source.Length && source[i + 1] == '\n') i++;
                if (++lines > 10000) throw new ArgumentException("Select at most 10,000 lines.");
            }
        }
    }

    internal static string Clean(string source, List<string> notes)
    {
        Validate(source);
        string normalized = source.ReplaceLineEndings("\n");
        if (normalized.Contains('\x1b'))
        {
            normalized = Ansi.Replace(normalized, "");
            notes.Add("Terminal colour sequences removed.");
        }
        foreach (char c in normalized)
            if (c is '\ufffe' or '\uffff' || char.IsControl(c) && c is not ('\n' or '\t'))
                throw new ArgumentException("Unsupported control or noncharacter. Use plain text without control sequences.");
        return normalized;
    }

    public static Document Read(string source, bool infer = true)
    {
        var notes = new List<string>();
        return Parse(Clean(source, notes), infer, notes);
    }

    internal static Document Parse(string normalized, bool infer, List<string> notes)
    {
        if (QuotedTsv.Read(normalized, out _) != QuoteShape.None)
        {
            notes.Add("Quoted fields kept as text. Choose Excel for cells.");
            return new([new Code(normalized)], notes, true);
        }
        int initialNotes = notes.Count;
        var lines = normalized.Split('\n');
        var blocks = new List<Block>();
        int totalCells = 0;
        for (int i = 0; i < lines.Length;)
        {
            string s = lines[i], t = s.Trim();
            var match = Prefix.Match(s);
            bool listContext = blocks.LastOrDefault() is Line { Marker.Length: > 0 };
            bool nestedMarker = match.Success && match.Groups[2].Value[0] != '#' && listContext;
            // A complete frame is stronger evidence than the margin added by a terminal.
            // Explicit code fences are consumed as a block and never reach this branch.
            if (s.StartsWith("    ", StringComparison.Ordinal) && !nestedMarker && !s.Contains('\t') &&
                !(i + 1 < lines.Length && IsOpening(t) && FrameColumns(t) >= 2))
            {
                int start = i++;
                while (i < lines.Length && lines[i].StartsWith("    ", StringComparison.Ordinal) && !lines[i].Contains('\t')) i++;
                blocks.Add(new Code(string.Join("\n", lines[start..i])));
                continue;
            }
            if (Fence(t))
            {
                int start = i++;
                var fence = new string(t[0], t.TakeWhile(x => x == t[0]).Count());
                while (i < lines.Length && !(lines[i].Trim().StartsWith(fence, StringComparison.Ordinal) && lines[i].Trim().All(x => x == t[0]))) i++;
                if (i == lines.Length) { notes.Add("Unclosed fence kept."); blocks.Add(new Code(string.Join("\n", lines[start..]))); }
                else blocks.Add(new Code(string.Join("\n", lines[(start + 1)..i++])));
                continue;
            }
            // Raw markup is source text. A closing tag can be nested or absent. An
            // apparent Markdown link later in that source must stay inert as well.
            if (OpaqueBlock.IsMatch(t.AsSpan().TrimStart('\uFEFF')))
            {
                blocks.Add(new Code(string.Join("\n", lines[i..])));
                notes.Add("Markup source kept as literal text.");
                break;
            }
            if (i + 1 < lines.Length && Table(lines, ref i, infer, blocks, notes))
            {
                if (blocks[^1] is Grid grid)
                {
                    totalCells += grid.Rows.Length * grid.Rows[0].Length;
                    if (totalCells > 20000) throw new ArgumentException("Select at most 20,000 cells in total.");
                }
                continue;
            }
            if (!match.Success) blocks.Add(new Line(s));
            else
            {
                string m = match.Groups[2].Value, body = match.Groups[3].Value;
                blocks.Add(m[0] == '#' ? new Line(Heading(body), m.Length) : new Line(body, 0, m, match.Groups[1].Length, s));
            }
            i++;
        }
        return new(blocks, notes.Distinct().ToList(), notes.Count != initialNotes);
    }
    // Unframed command-line tables often use ----+---- or ───┼───. Require a
    // horizontal run on each side of each junction and verify the count against the cells.
    static int RuleColumns(string line)
    {
        if (line.Length < 3 || !"-─━═=".Contains(line[0])) return 0;
        int columns = 1, run = 0;
        foreach (char c in line)
        {
            if ("-─━═=".Contains(c)) run++;
            else if (run > 0 && "+┼╋╬╪╫".Contains(c)) { columns++; run = 0; }
            else return 0;
        }
        return run > 0 && columns > 1 ? columns : 0;
    }
    static bool PipeRule(string line)
    {
        if (!line.Contains('|') || !line.Contains('-') || line.AsSpan().IndexOfAnyExcept("|:- ") >= 0) return false;
        var cells = Pipes(line, '|');
        return cells.Length >= 2 && cells.All(x => Rule.IsMatch(x));
    }

    // A rectangular frame needs the same number of horizontal segments as
    // data cells. Mixed corner roles can indicate a span or a damaged copy.
    static int FrameColumns(string line)
    {
        var (right, divider) = line[0] switch
        {
            '+' => ('+', '+'),
            '┌' => ('┐', '┬'),
            '╭' => ('╮', '┬'),
            '┏' => ('┓', '┳'),
            '╔' => ('╗', '╦'),
            '├' => ('┤', '┼'),
            '┣' => ('┫', '╋'),
            '╠' => ('╣', '╬'),
            '╞' => ('╡', '╪'),
            '╟' => ('╢', '╫'),
            '└' => ('┘', '┴'),
            '╰' => ('╯', '┴'),
            '┗' => ('┛', '┻'),
            '╚' => ('╝', '╩'),
            _ => ('\0', '\0')
        };
        if (line[^1] != right) return -1;
        int columns = 1, span = 0;
        foreach (char c in line.AsSpan(1, line.Length - 2))
        {
            if ("-─━═=:".Contains(c)) span++;
            else if (span > 0 && c == divider) { columns++; span = 0; }
            else return -1;
        }
        return span == 0 ? -1 : columns;
    }

    static bool LastBorder(string[] lines, int index, char left)
    {
        if ("└╚╰┗".Contains(left)) return true;
        if (index + 1 == lines.Length) return left == '+';
        string next = lines[index + 1].Trim();
        if (Border.IsMatch(next)) return true;
        if (left != '+') return false;
        // In ASCII a lower border looks like a row separator. Require another
        // framed row and keep a new Markdown header in the following block.
        return !next.StartsWith('|') || index + 2 < lines.Length && PipeRule(lines[index + 2].Trim());
    }

    static bool IsOpening(string line) =>
        line.Length > 0 && "+┌╔╭┏".Contains(line[0]) && Border.IsMatch(line);

    static bool Table(string[] a, ref int i, bool infer, List<Block> blocks, List<string> notes)
    {
        int j = i;
        string opening = a[j].Trim();
        bool top = IsOpening(opening);
        if (top) { j++; if (Border.IsMatch(a[j].Trim())) return false; }
        string first = a[j].Trim();
        int separator = first.AsSpan().IndexOfAny("│┃║|");
        char sep = a[j].Contains('\t') ? '\t' : separator < 0 ? '\0' : first[separator];
        bool spaced = sep == 0;
        if (top && (spaced || sep == '\t')) return false;
        if (spaced && (!Gaps.IsMatch(first) || Prefix.IsMatch(a[j]))) return false;
        var rows = new List<string[]>();
        bool header = false, markdown = false, bad = false, closed = false;
        bool adjacentRow = false, possibleWrap = false;
        int width = 0, cellCount = 0;
        for (; j < a.Length; j++)
        {
            string t = a[j].Trim();
            if (Fence(t) && sep != '\t') break;
            if (!top && rows.Count > 0 && sep == '|' && t.Contains('|') && j + 1 < a.Length &&
                PipeRule(a[j + 1].Trim()) && !PipeRule(t)) break;
            if (!top && !spaced && sep != '\t' && rows.Count == 1 && !header && RuleColumns(t) is > 0 and var columns)
            {
                bad |= columns != width;
                header = true;
                continue;
            }
            if (!spaced && sep != '\t' && t.Length > 0 && "+┌└├╔╚╠╭╰┣┏┗╞╟".Contains(t[0]) && Border.IsMatch(t))
            {
                bad |= FrameColumns(t) != width;
                if (top) bad |= (opening[0] == '+') != (t[0] == '+');
                if (LastBorder(a, j, t[0])) { closed = true; j++; break; }
                if (rows.Count == 1) header = true;
                adjacentRow = false;
                continue;
            }
            if (spaced && (!Gaps.IsMatch(t) || Prefix.IsMatch(a[j])) || !spaced && !a[j].Contains(sep)) break;
            if (sep != '\t' && a[j].Contains('\t')) { bad = true; }
            if (spaced && !infer && rows.Count == 1 && !header && t.Length > 0 && t[0] is not ('-' or ':' or '=' or '─' or '━' or '═')) return false;
            // A path ending in a backslash or an unmatched backtick is literal
            // terminal data. Neither character can consume a frame separator.
            var row = spaced ? Gaps.Split(t) : sep == '\t' ? a[j].Split(sep) : Pipes(t, sep, !top && sep == '|');
            if (top && (!t.StartsWith(sep) || !t.EndsWith(sep))) bad = true;
            if (width == 0) width = row.Length;
            if (width < 2 || width > 128 || row.Length != width) bad = true;
            if (!top && sep != '\t' && rows.Count == 1 && !header)
            {
                int rules = row.Count(x => Rule.IsMatch(x));
                if (row.Length > 0 && rules == row.Length)
                {
                    header = true; markdown = sep == '|'; continue;
                }
                if (spaced && !infer) return false;
                if (rules != 0 && row.Any(x => x.Length >= 2 && Rule.IsMatch(x))) bad = true;
            }
            // An empty key on a consecutive physical line may be a continuation.
            // Keep all source lines instead of guessing a row split or joining values.
            if (top && adjacentRow && row.Length > 1 && row[0].Length == 0 && row.Any(x => x.Length != 0))
                possibleWrap = true;
            adjacentRow = true;
            cellCount += row.Length;
            if (cellCount > 20000) throw new ArgumentException("Select at most 20,000 cells.");
            rows.Add(row);
        }
        if (top && (!closed || FrameColumns(opening) != width)) bad = true;
        bool guessed = !top && sep != '\t' && !header;
        if (rows.Count < 2) return false;
        if (guessed && (!infer || spaced && rows.Count < 3 || sep == '|' && !first.StartsWith('|') && rows.Count < 3))
        {
            if (!infer && rows.Count > 2)
            {
                blocks.Add(new Code(string.Join("\n", a[i..j])));
                notes.Add("Unconfirmed columns kept as text.");
                i = j; return true;
            }
            return false;
        }
        if (bad || possibleWrap)
        {
            notes.Add(possibleWrap ? "Possible wrapped row. Kept as text." : "Irregular table kept as text.");
            blocks.Add(new Code(string.Join("\n", a[i..j]))); i = j; return true;
        }
        if (guessed) notes.Add("Inferred columns. Check boundaries or turn off inference.");
        blocks.Add(new Grid(rows.ToArray(), header, markdown, guessed)); i = j; return true;
    }
}
