using System.Xml.Linq;
using PasteLens;

internal static class TypedChecks
{
    static readonly XNamespace S = "urn:schemas-microsoft-com:office:spreadsheet";
    public static int Run()
    {
        int count = 0, errors = 0;
        void Check(bool value, string name)
        {
            count++;
            if (!value && ++errors <= 12) Console.Error.WriteLine("FAIL " + name);
        }
        string[] SplitRows(string input) => input.ReplaceLineEndings("\n").Split('\n');
        string Guard(string v) => v.Length == 0 ? v : "'" + v;
        void Matrix(string label, Payload? payload, string[][] expected)
        {
            string guards = string.Join("\r\n", expected.Select(row => string.Join("\t", row.Select(Guard))));
            Check(payload?.Text == guards, label + " guarded TSV");
            string? text = payload?.SpreadsheetXml;
            if (text is null) { Check(false, label + " missing typed data"); return; }
            var root = XElement.Parse(text, LoadOptions.PreserveWhitespace);
            var table = root.Elements(S + "Worksheet").Single().Elements(S + "Table").Single();
            var rows = table.Elements(S + "Row").ToArray();
            var cells = rows.SelectMany(row => row.Elements(S + "Cell")).ToArray();
            var style = root.Element(S + "Styles")!.Elements(S + "Style").Single(e => (string?)e.Attribute(S + "ID") == "Text");
            Check(payload!.Html == null && root.Name == S + "Workbook" && rows.Length == expected.Length &&
                (string?)style.Element(S + "NumberFormat")?.Attribute(S + "Format") == "@", label + " sheet shape and style");
            Check(!root.DescendantsAndSelf().Attributes().Any(a => a.Name.LocalName is "Formula" or "HRef" or "MergeAcross" or "MergeDown")
                  && cells.All(cell => (string?)cell.Attribute(S + "StyleID") == "Text" &&
                      cell.Elements().Single() is { } data && data.Name == S + "Data" && !data.HasElements &&
                      (string?)data.Attribute(S + "Type") == "String"), label + " literal cells only");
            Check(rows.Length == expected.Length && rows.Zip(expected).All(pair =>
                pair.First.Elements(S + "Cell").Select(v => v.Value).SequenceEqual(pair.Second)), label + " exact XML values");
        }
        string[][] values = [
            ["00071", "=1+1", "-25.00", "+00.50", "11/12/2026", "001.00"],
            ["'abc", "東京 🚀", "  a  b  ", "< & >", "1e03", "@X"],
            ["=SUM(1,2)", "@SUM(1,2)", "2026-01-01", "\u200b=1+1", "+42", "12345678901234567890"],
            ["2027/10", "001", "false", "", "A&B\"", "e\u0301"],
            ["<Cell ss:Formula=\"=12+3\">", "</Data></Cell><Cell/>", "]]>", " \uFEFF=2", "＝3", "'"],
            ["", "", "A", "B", "", ""]];
        foreach (var ending in new[] { "\n", "\r", "\r\n" })
        {
            string s = string.Join(ending, values.Select(x => string.Join('\t', x)));
            Matrix("manual TSV", Writer.Make(s, Target.Excel), values);
            Matrix("automatic TSV", Automatic.Convert(s, Target.Excel), values);
        }
        Matrix("mixed table", Writer.Make("# Notes\n\n| ID | Cost |\n| --- | --- |\n| 0001 | -4.00 |\n| 0002 | x\\|y |\n", Target.Excel),
            [["Notes"], [""], ["ID", "Cost"], ["0001", "-4.00"], ["0002", "x|y"], [""]]);
        Matrix("box", Automatic.Convert("+---+---+\n| ID | V |\n+---+---+\n| 007 | =1 |\n+---+---+", Target.Excel),
            [["ID", "V"], ["007", "=1"]]);
        foreach (string v in new[] { "0001", "-25.00", "+1", "=1+1", "'=x", "1e03", "1E-8", "3/4", "2026-12-30", "12:40", "5.00", "1,000.0", "TRUE", "2027/10", "1.2%" })
        {
            var payload = Automatic.Convert(v, Target.Excel);
            if (payload != null) Matrix("coercion " + v, payload, [[v]]);
            else Check(false, "coercion " + v + " bypass");
        }
        foreach (string s in new[] { "ordinary prose", "1 item", "2026 report", "3/4 full", "example.com", "123", "12345\nplain" })
            Check(Automatic.Convert(s, Target.Excel) == null, "no change " + s);
        foreach (string s in new[] { "=1+1", "  A\n=2\n0003", "a\r\n\r\n=4\r\n", new string('x', 32766) })
            Matrix("literal", Writer.Make(s, Target.Excel), SplitRows(s).Select(x => new[] { x }).ToArray());
        string tooMany = string.Join("\n", Enumerable.Repeat("a|b|c", 6666)) + "\n\nfirst\nsecond";
        try { Writer.Make(tooMany, Target.Excel); Check(false, "total grid plus prose limit"); }
        catch (ArgumentException) { Check(true, "total limit"); }
        var denseRow = Enumerable.Repeat("x", 100).ToArray();
        var dense = Enumerable.Repeat(denseRow, 200).ToArray();
        string Tiles(int size) => string.Join('\n', dense.Take(size).Select(r => string.Join('\t', r)));
        var maximum = Writer.Make(Tiles(200), Target.Excel);
        Matrix("20,000 cells", maximum, dense);
        Check(maximum.SpreadsheetXml!.Length < 2000000, "bounded dense representation");
        Matrix("11,999-unit automatic", Automatic.Convert(Tiles(60), Target.Excel), dense.Take(60).ToArray());
        Check(Automatic.Convert(Tiles(61), Target.Excel) == null, "over automatic cutoff");
        try { Writer.Make(Tiles(200) + "\nA", Target.Excel); Check(false, "20,001 cells rejected"); }
        catch (ArgumentException) { Check(true, "20,001 cells rejected"); }
        var empty = Enumerable.Repeat("", 128).ToArray();
        Matrix("128 empty columns", Writer.Make(string.Join('\t', empty), Target.Excel), [empty]);
        Console.WriteLine($"Typed spreadsheet checks {count - errors}/{count} passed");
        if (errors > 0) throw new InvalidOperationException("Typed spreadsheet regression");
        return count;
    }
}
