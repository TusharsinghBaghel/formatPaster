using PasteLens;

// Expected text comes directly from synthetic cell values without calling the production reader.
internal static class SpreadsheetChecks
{
    public static int Run()
    {
        int count = 0, errors = 0;
        void Verify(bool condition, string label)
        {
            count++;
            if (!condition && errors++ < 6) Console.Error.WriteLine("FAIL " + label);
        }
        var values = new[] { "=1+1", "-1", "+11", "@x", "- 13", "* 5", "1. Data", "# 15", "'0001", "001234", "١٢٣", " ", "", "0000-01-00", "-0.33", "1E8", "  =SUM(A1:B2)", "a\"b", "\"=1\"", "=IF(B2,\"Yes\",\"No\")", "     001", "~", "**a**", " [x](javascript:x)", "[x](https://example.org)", "```", "~~~", "A|B", "---|---", " \uFEFF=40", "\u200B+1", "👨‍👩‍👦", "中", "3/4", "1:45", "a\u0301", "=A1&\"-\"&B2", "=HYPERLINK(\"https://example.org\")" };
        string Guard(string value) => value.Length == 0 ? "" : "'" + value;
        string Row(IEnumerable<string> row) => string.Join("\t", row);
        var random = new Random(1717);
        for (int i = 0; i < 512; i++)
        {
            int rows = random.Next(1, 12), columns = random.Next(2, 11);
            var data = Enumerable.Range(0, rows).Select(_ => Enumerable.Range(0, columns).Select(_ => values[random.Next(values.Length)]).ToArray()).ToArray();
            string input = string.Join(new[] { "\n", "\r", "\r\n" }[i % 3], data.Select(Row));
            string expected = string.Join("\r\n", data.Select(row => Row(row.Select(Guard))));
            Verify(Writer.Make(input, Target.Excel).Text == expected, "literal TSV " + i);
            var automatic = Automatic.Convert(input, Target.Excel);
            Verify(automatic?.Text == expected || automatic == null && expected == input, "automatic TSV " + i);
        }
        foreach (var v in new[] { "-1", "-0.33", "=A1+B1", "- 1", "@name", "=A1/B1", "-2e6", " +SUM(A:A)", "\u200B=3", "\uFEFF-4", " \u200C@x", "00012345", "1234567890123456" })
        {
            Verify(Automatic.Convert(v, Target.Excel)?.Text == Guard(v), "auto literal " + v);
            Verify(Writer.Make(v, Target.Excel).Text == Guard(v), "manual literal " + v);
        }
        foreach (var v in new[] { "=1", "-40.50", "+2", "@id", "=1*2*3", "=A1&B2", "0012", "1E8", "=IF(A1<0,1,2)" })
        {
            var input = "|Field|Value|\n|-|-|\n|Example|" + v + "|";
            Verify(Writer.Make(input, Target.Excel).Text == "'Field\t'Value\r\n'Example\t" + Guard(v), "markdown " + v);
        }
        foreach (var v in new[] { "\n", "\r\n", "\r", "\u0085", "\u2028", "\u2029", "\f" })
        {
            var input = "A\t=1" + v + "0001\t-2";
            Verify(Writer.Make(input, Target.Excel).Text == "'A\t'=1\r\n'0001\t'-2", "record separator");
        }
        foreach (var n in new[] { 32766, 32767 })
        {
            try
            {
                var output = Writer.Make(new string('x', n), Target.Excel);
                Verify(n == 32766 && output.Text.Length == 32767, "cell limit");
            }
            catch (ArgumentException) { Verify(n == 32767, "cell limit rejected"); }
        }
        foreach (var val in new[] { "ordinary text", "not a table", "hello, world" })
            Verify(Automatic.Convert(val, Target.Excel) == null, "avoid ordinary conversion");
        const string mixed = "# Orders\n\n| ID | Value |\n| -- | --- |\n| 00002 | -1.99 |\n| 00003 | =1+2 |\n\n- 10";
        const string mixedExpected = "'Orders\r\n\r\n'ID\t'Value\r\n'00002\t'-1.99\r\n'00003\t'=1+2\r\n\r\n'- 10";
        Verify(Writer.Make(mixed, Target.Excel).Text == mixedExpected, "mixed preview");
        Verify(Writer.Make(mixed + "\n  -   0002", Target.Excel).Text == mixedExpected + "\r\n'  -   0002", "literal indentation beside grid");
        Verify(Automatic.Convert(mixed, Target.Excel)?.Text == mixedExpected, "mixed automatic");
        Verify(Automatic.Convert("# Title\n| A | B |\n|-|-|\n| 001 | Two |", Target.Excel)?.Text == "'Title\r\n'A\t'B\r\n'001\t'Two", "automatic heading with table");
        Verify(Automatic.Convert("a|b\n---|---\n1|2|3", Target.Excel) == null, "malformed Markdown bypass");
        Console.WriteLine($"Spreadsheet checks {count - errors}/{count} passed");
        if (errors != 0) throw new InvalidOperationException("SpreadsheetChecks regression");
        return count;
    }
}
