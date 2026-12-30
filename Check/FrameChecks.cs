using PasteLens;
using System.Xml.Linq;

internal static class FrameChecks
{
    public static int Run()
    {
        int count = 0, errors = 0;
        void Test(bool pass, string label)
        {
            count++; if (!pass && errors++ < 18) Console.Error.WriteLine("FAIL " + label);
        }
        XElement Word(string input) =>
            XElement.Parse("<doc>" + Writer.Make(input, Target.Word).Html + "</doc>", LoadOptions.PreserveWhitespace);
        var ambiguous = new Dictionary<string, string>
        {
            ["merged bottom"] = "+----+----+\n| ID | V |\n+----+----+\n|A|B|\n+---------+",
            ["merged header"] = "┌──────┐\n│A │B │\n├──┼──┤\n│a │b │\n└──┴──┘",
            ["merged middle"] = "┌──┬──┐\n│A │B │\n├──┴──┤\n│a │b │\n└──┴──┘",
            ["unequal columns"] = "┌──┬──┬──┐\n│A │B │C │\n├──┴──┼──┤\n│ab   │c │\n└─────┴──┘",
            ["absent bottom"] = "┌──┬──┐\n│A │B │\n├──┼──┤\n│a │b │",
            ["truncated row"] = "+---+---+\n| A | B |\n+---+---+\n| x | y \n+---+---+",
            ["nested grid"] = "+-----+-----+\n| A | B |\n+-----+-----+\n| x | +---+ |\n|   | | y | |\n|   | +---+ |\n+-----+-----+",
            ["extra divider"] = "+---+---+\n| A | B |\n+---+---+---+\n| x | y |\n+---+---+",
            ["wrong corner"] = "┌──┬──┐\n│A │B │\n├──┼──┤\n│a │b │\n└──┴──┐",
            ["incomplete code"] = "|ID|Text|\n|--|--|\n|1|unfinished `x|",
            ["incomplete double code"] = "|ID|Text|\n|--|--|\n|1|unfinished ``x|",
            ["broken rule"] = "|ID|Text|\n|--|x|\n|1|y|",
            ["broken alignment"] = "|id|val|\n|:--|:aa:|\n|a|12|",
            ["short Markdown row"] = "| A | B |\n| -- | -- |\n| 1 | 2 |\n| 3 |",
        };
        foreach (var (name, input) in ambiguous)
        {
            string crlf = input.ReplaceLineEndings("\r\n");
            Test(!Word(input).Descendants("table").Any(), "no invented Word grid " + name);
            Test(Writer.Make(input, Target.Plain).Text == crlf, "literal retention " + name);
            Test(Writer.Make(input, Target.Excel).Text == string.Join("\r\n", input.Split('\n').Select(row => "'" + row)), "guarded one-column fallback " + name);
            Test(Automatic.Convert(input, Target.Word) == null && Automatic.Convert(input, Target.WhatsApp) == null, "native bypass " + name);
        }
        const string ascii = "+---+---+\n| A | B |\n+---+---+\n| x | y |\n+---+---+";
        foreach (string tail in new[] { "following | prose", "more | text | here", "Notes: left | right", "echo a | echo b", "a|b" })
        {
            string input = ascii + "\n" + tail;
            var doc = Word(input);
            Test(doc.Element("p")?.Value == tail && doc.Descendants("td").Select(c => c.Value).SequenceEqual(["x", "y"]), "detach trailing prose " + tail);
            Test(Writer.Make(input, Target.Excel).Text == "'A\t'B\r\n'x\t'y\r\n'" + tail, "spreadsheet prose row " + tail);
        }
        foreach (var pair in new[] {
            (ascii + "\n|ID|Price|\n|--|--|\n|2|3|", "2", "3"),
            (ascii + "\n" + ascii, "x", "y"),
            (ascii + "\n┌──┬──┐\n│A │B │\n├──┼──┤\n│a │b │\n└──┴──┘", "a", "b")
        })
        {
            var doc = Word(pair.Item1);
            Test(doc.Elements("table").Count() == 2 && doc.Descendants("td").Select(x => x.Value).SequenceEqual(["x", "y", pair.Item2, pair.Item3]), "adjacent typed tables " + pair.Item2);
        }
        string rows = "+---+---+\n| A | B |\n+---+---+\n| 1 | 2 |\n+---+---+\n| 3 | 4 |\n+---+---+";
        Test(Word(rows).Descendants("td").Select(x => x.Value).SequenceEqual(["1", "2", "3", "4"]), "row rules between every row");
        Test(Writer.Make("|ID|Value|\n|--|-----|\n|0|`a|b`|\n|1|x\\|y|", Target.Plain).Text ==
            "ID | Value\r\n0  | a|b\r\n1  | x|y", "balanced and escaped pipes");
        Console.WriteLine($"Table boundary checks {count - errors}/{count} passed");
        if (errors != 0) throw new InvalidOperationException("Table regressions");
        return count;
    }
}
