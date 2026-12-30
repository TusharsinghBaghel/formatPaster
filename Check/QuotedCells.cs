using PasteLens;
using System.Xml.Linq;

internal static class QuotedCells
{
    static readonly XNamespace S = "urn:schemas-microsoft-com:office:spreadsheet";
    static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
    static string Escape(string value) => value.Length == 0 ? "" : "'" +
        value.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\t", "\\t");

    public static int Run()
    {
        int count = 0, failed = 0;
        void Test(bool condition, string label)
        {
            count++;
            if (!condition && failed++ < 12) Console.Error.WriteLine("FAIL " + label);
        }
        bool Exact(Payload? payload, string[][] cells)
        {
            if (payload?.SpreadsheetXml == null || payload.Html != null) return false;
            var root = XElement.Parse(payload.SpreadsheetXml, LoadOptions.PreserveWhitespace);
            var rows = root.Descendants(S + "Row").ToArray();
            return rows.Length == cells.Length && rows.Zip(cells).All(pair =>
                pair.First.Elements(S + "Cell").Select(x => x.Value).SequenceEqual(pair.Second)) &&
                !root.DescendantsAndSelf().Attributes().Any(a => a.Name.LocalName is "Formula" or "HRef") &&
                root.Descendants(S + "Data").All(x => !x.HasElements && (string?)x.Attribute(S + "Type") == "String");
        }
        bool Guarded(Payload? payload, string[][] cells) => payload?.Text ==
            string.Join("\r\n", cells.Select(row => string.Join("\t", row.Select(Escape))));
        const string example = "ID\tNote\n0007\t\"first\n=1+1\"\n0008\tok";
        string[][] expected = [["ID", "Note"], ["0007", "first\n=1+1"], ["0008", "ok"]];
        var sample = Writer.Make(example, Target.Excel);
        Test(Exact(sample, expected), "a line break stays in one XML cell");
        Test(Guarded(sample, expected) && sample.Notes.Any(n => n.Contains("\\n")), "guarded fallback is one physical line per row and explains escapes");
        Test(Exact(Automatic.Convert(example, Target.Excel), expected), "automatic typed multiline");
        Test(Exact(Writer.Make(example + "\r\n", Target.Excel), [.. expected, [""]]), "trailing physical newline preserved");
        foreach (var mode in new[] { Target.Plain, Target.Word, Target.WhatsApp })
        {
            var p = Writer.Make(example, mode);
            Test(p.Notes.Count != 0 && p.Text.Contains(example.ReplaceLineEndings("\r\n")) &&
                 p.Html?.Contains("<table") != true && Automatic.Convert(example, mode) == null, "no partial grid " + mode);
        }
        Test(Exact(Writer.Make("\"=1\"\t\"0007\"", Target.Excel), [["\"=1\"", "\"0007\""]]),
            "single-line quote literals unchanged without structural evidence");
        Test(Exact(Writer.Make("A\t\"a\tb\"\t\"x\"\"y\"", Target.Excel), [["A", "a\tb", "x\"y"]]), "quoted tab and escaped quote");
        Test(Exact(Writer.Make("A\t\"x\ny\"\t=IF(B1,\"x\",\"y\")", Target.Excel),
            [["A", "x\ny", "=IF(B1,\"x\",\"y\")"]]), "unquoted inline quotes remain literal");
        foreach (string malformed in new[] { "ID\tX\n1\t\"open\n=1+1", "ID\tX\n1\t\"a\nb\"more", "A\tB\n1\t\"a\tb\"\t=4", "a\t\"a\tb\"\na\t\"unterminated" })
        {
            string[][] physical = malformed.Split('\n').Select(row => row.Split('\t')).ToArray();
            var p = Writer.Make(malformed, Target.Excel);
            Test(Exact(p, physical) && Guarded(p, physical) && p.Notes.Any(n => n.Contains("physical")),
                "malformed quotes keep guarded physical fields with warning");
            Test(Automatic.Convert(malformed, Target.Word) == null, "malformed quotes never produce partial Word grids");
        }
        string[] values = ["", "00007", "2026-12-30", "1E-9", "-0.00", "+42", "2027/4", "  one  ", "001234567890123456",
            "'abc", "3/4", "=1+1", "say \"yes\"", "\t@formula", "\n=1+2", "x\n-1", "+1\n", "a\\b\t\tc", "👩🏽‍💻", "\u200b=4",
            "</Data><Cell ss:Formula=\"=1\"/>", "e\u0301", "line\nline\nline", "=IF(A1>0,\"é\",\"東京\")", "\n", "\t", "\n\""];
        var random = new Random(4764);
        for (int i = 0; i < 96; i++)
        {
            int width = random.Next(2, 9);
            string[][] matrix = Enumerable.Range(0, random.Next(1, 10)).Select(_ =>
                Enumerable.Range(0, width).Select(_ => values[random.Next(values.Length)]).ToArray()).ToArray();
            matrix[0][i % width] = i % 2 == 0 ? "x\n=1+1" : "x\t@ref";
            string Encode(string x) => i % 4 == 0 || x.AsSpan().IndexOfAny('\t', '\n', '"') >= 0 ? Quote(x) : x;
            string s = string.Join('\n', matrix.Select(row => string.Join('\t', row.Select(Encode))))
                .Replace("\n", new[] { "\n", "\r", "\r\n" }[i % 3]);
            var p = Writer.Make(s, Target.Excel);
            var a = Automatic.Convert(s, Target.Excel);
            Test(Exact(p, matrix) && Guarded(p, matrix) && Exact(a, matrix) && Guarded(a, matrix), "generated quoted matrix " + i);
        }
        bool Reject(string text)
        {
            try { Writer.Make(text, Target.Excel); return false; }
            catch (ArgumentException) { return true; }
        }
        string Lines(int n) => "a\t" + Quote(new string('\n', n));
        Test(Exact(Writer.Make(Lines(253), Target.Excel), [["a", new string('\n', 253)]]), "253 embedded line feeds");
        Test(Reject(Lines(254)) && Automatic.Convert(Lines(254), Target.Excel) == null, "reject over spreadsheet line-feed limit");
        Test(Reject("a\t" + Quote(new string('\t', 16384))), "guarded value length bound includes expansion");
        Test(Reject(new string('\t', 128) + Quote("a\nb")), "129 logical columns rejected");
        Test(Reject(string.Join("\n", Enumerable.Repeat("A\t\"x\ty\"\tC", 6667))), "20,001 logical cells rejected");
        Console.WriteLine($"Quoted spreadsheet checks {count - failed}/{count} passed");
        if (failed != 0) throw new InvalidOperationException("Quoted cell regression");
        return count;
    }
}
