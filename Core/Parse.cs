using System.Text.RegularExpressions;

namespace PasteLens;

public abstract record Block;
public record Line(string Text, int Level = 0, string Marker = "") : Block;
public record Code(string Text) : Block;
public record Grid(string[][] Rows, bool Header, bool Markdown, bool Inferred) : Block;
public record Document(List<Block> Blocks, List<string> Notes, bool NeedsReview);
public static class Reader
{
    const RegexOptions Options = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;
    static readonly Regex Gaps = new(" {2,}", Options);
    static readonly Regex Rule = new(@"^:?-+:?$", Options);
    static readonly Regex Border = new(@"^[+┌└├╔╚╠╭╰┣┏┗][─━═+┼┬┴╦╩╬╋┳┻:-]+[+┐┘┤╗╝╣╮╯┫┓┛]$", Options);
    static readonly Regex Prefix = new(@"^ {0,3}(#{1,6}|[-+*]|\d{1,6}[.)]) +(.+)$", Options);
    static readonly Regex Ansi = new(@"\x1b\[[0-9;]*m", Options);
    static string[] Pipes(string s, char c)
    {
        var cells = new List<string>();
        int start = s.StartsWith(c) ? 1 : 0;
        bool quoted = false;
        for (int j = start; j < s.Length; j++)
        {
            if (s[j] == '\\' && j + 1 < s.Length) { j++; continue; }
            if (s[j] == '`') quoted = !quoted;
            if (!quoted && s[j] == c) { cells.Add(s[start..j].Trim()); start = j + 1; }
        }
        if (start < s.Length) cells.Add(s[start..].Trim());
        return cells.ToArray();
    }
    public const int MaxInput = 200000;
    internal static void Validate(string source)
    {
        if (source.Length > MaxInput || source.Contains('\0')) throw new ArgumentException("Use up to 200,000 characters without NUL.");
        int lines=1;
        for(int i=0;i<source.Length;i++)
        {
            char ch=source[i];
            if(char.IsSurrogate(ch)){
                if(!char.IsSurrogatePair(source,i)) throw new ArgumentException("Input contains incomplete Unicode.");
                i++;
            }
            else if(ch is '\n' or '\r' or '\f' or '\u0085' or '\u2028' or '\u2029'){
                if(ch=='\r'&&i+1<source.Length&&source[i+1]=='\n')i++;
                if(++lines>10000)throw new ArgumentException("Select at most 10,000 lines.");
            }
        }
    }

    internal static string Clean(string source, List<string> notes)
    {
        Validate(source);
        string normalized=source.ReplaceLineEndings("\n");
        if(normalized.Contains('\x1b')){
            normalized=Ansi.Replace(normalized, "");
            notes.Add("Terminal colour sequences removed.");
        }
        if(normalized.Any(c=>char.IsControl(c)&&c is not ('\n' or '\t')))
            throw new ArgumentException("Unsupported control characters. Only text and terminal colours are accepted.");
        return normalized;
    }

    public static Document Read(string source, bool infer = true)
    {
        var notes=new List<string>();
        return Parse(Clean(source,notes),infer,notes);
    }

    internal static Document Parse(string normalized,bool infer,List<string> notes)
    {
        int initialNotes = notes.Count;
        var lines = normalized.Split('\n');
        var blocks = new List<Block>();
        for (int i = 0; i < lines.Length;)
        {
            var s = lines[i]; var t = s.Trim();
            if (t.StartsWith("```") || t.StartsWith("~~~"))
            {
                int start = i++;
                var fence = new string(t[0], t.TakeWhile(x => x == t[0]).Count());
                while (i < lines.Length && !(lines[i].Trim().StartsWith(fence, StringComparison.Ordinal) && lines[i].Trim().All(x => x == t[0]))) i++;
                if (i == lines.Length) { notes.Add("Unclosed fence kept."); blocks.Add(new Code(string.Join("\n", lines[start..]))); }
                else blocks.Add(new Code(string.Join("\n", lines[(start + 1)..i++])));
                continue;
            }
            if (i + 1 < lines.Length && Table(lines, ref i, infer, blocks, notes)) continue;
            var match = Prefix.Match(s);
            if (!match.Success) blocks.Add(new Line(s));
            else
            {
                var m = match.Groups[1].Value;
                blocks.Add(m[0] == '#' ? new Line(match.Groups[2].Value, m.Length) : new Line(match.Groups[2].Value, 0, m));
            }
            i++;
        }
        return new(blocks, notes.Distinct().ToList(), notes.Count != initialNotes);
    }
    static bool Table(string[] a, ref int i, bool infer, List<Block> blocks, List<string> notes)
    {
        int j = i;
        bool top = Border.IsMatch(a[j].Trim());
        if (top) { j++; if (Border.IsMatch(a[j].Trim())) return false; }
        string first = a[j].Trim();
        char sep = a[j].Contains('\t') ? '\t' : first.FirstOrDefault(c => "│┃║|".Contains(c));
        bool spaced = sep == 0;
        if (spaced && (!Gaps.IsMatch(first) || Prefix.IsMatch(a[j]))) return false;
        var rows = new List<string[]>();
        bool header = false, markdown = false, bad = false;
        int width = 0;
        for (; j < a.Length; j++)
        {
            string t = a[j].Trim();
            if (!spaced && sep != '\t' && Border.IsMatch(t))
            {
                if (rows.Count == 1) header = true;
                if ("└╚╰┗".Contains(t[0])) { j++; break; }
                continue;
            }
            if (spaced && (!Gaps.IsMatch(t) || Prefix.IsMatch(a[j])) || !spaced && !a[j].Contains(sep)) break;
            if (!spaced && sep != '\t' && !top && t.StartsWith(sep) != first.StartsWith(sep)) bad = true;
            var row = spaced ? Gaps.Split(t) : sep == '\t' ? a[j].Split(sep) : Pipes(t, sep);
            if (width == 0) width = row.Length;
            if (spaced && !infer && rows.Count == 1 && !header && !row.All(x => Rule.IsMatch(x))) return false;
            if (width < 2 || width > 128 || row.Length != width) bad = true;
            if (sep != '\t' && rows.Count == 1 && !header && row.All(x => Rule.IsMatch(x)))
            {
                header = true; markdown = sep == '|'; continue;
            }
            rows.Add(row);
        }
        bool guessed = spaced && !header || (!top && sep != '\t' && !header);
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
        if (bad)
        {
            notes.Add("Uneven columns kept as text.");
            blocks.Add(new Code(string.Join("\n", a[i..j]))); i = j; return true;
        }
        if (rows.Count * width > 20000) throw new ArgumentException("Select at most 20,000 cells.");
        if (guessed) notes.Add("Inferred columns. Check boundaries or turn off inference.");
        blocks.Add(new Grid(rows.ToArray(), header, markdown, guessed)); i = j; return true;
    }
}
