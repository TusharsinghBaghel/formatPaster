using System.Xml.Linq;
using PasteLens;

internal static class TerminalIntegrity
{
    public static int Run()
    {
        int total = 0, failed = 0;
        void Test(bool condition, string label)
        {
            total++;
            if (!condition && failed++ < 14) Console.Error.WriteLine("FAIL " + label);
        }
        static XElement Word(string input) =>
            XElement.Parse("<doc>" + Writer.Make(input, Target.Word).Html!.Replace("&nbsp;", "&#160;") + "</doc>", LoadOptions.PreserveWhitespace);
        static string[] Values(string input) => XElement.Parse(Writer.Make(input, Target.Excel).SpreadsheetXml!,
            LoadOptions.PreserveWhitespace).Descendants(XName.Get("Data", "urn:schemas-microsoft-com:office:spreadsheet")).Select(x => x.Value).ToArray();
        var frames = new[] {
            ("┌────┬────────┐", "├────┼────────┤", "└────┴────────┘", "│"),
            ("╭────┬────────╮", "├────┼────────┤", "╰────┴────────╯", "│"),
            ("╔════╦════════╗", "╠════╬════════╣", "╚════╩════════╝", "║"),
            ("┏━━━━┳━━━━━━━━┓", "┣━━━━╋━━━━━━━━┫", "┗━━━━┻━━━━━━━━┛", "┃"),
            ("+----+--------+", "+----+--------+", "+----+--------+", "|")
        };
        foreach (var (top, rule, bottom, bar) in frames)
        {
            string Row(string a, string b) => $"{bar}{a}{bar}{b}{bar}";
            string header = Row(" ID ", " Notes  ");
            string first = Row(" 07 ", " long   ");
            string next = Row("    ", " note   ");
            string wrapped = string.Join("\n", top, header, rule, first, next, bottom);
            var result = Writer.Make(wrapped, Target.Word);
            Test(!Word(wrapped).Descendants("table").Any() && result.Notes.Any(x => x.Contains("wrap", StringComparison.OrdinalIgnoreCase)),
                "wrapped rows require review " + bar);
            Test(result.Text == wrapped.ReplaceLineEndings("\r\n") && Values(wrapped).SequenceEqual(wrapped.Split('\n')),
                "wrapped source retained in both profiles " + bar);
            Test(Automatic.Convert(wrapped, Target.Word) == null && Automatic.Convert(wrapped, Target.WhatsApp) == null,
                "ambiguous automatic bypass " + bar);
            string ruled = string.Join("\n", top, header, rule, first, rule, next, bottom);
            Test(Values(ruled).SequenceEqual(["ID", "Notes", "07", "long", "", "note"]), "explicit empty-key row " + bar);
            string dashes = string.Join("\n", top, first, Row(" -- ", "   ---  "), bottom);
            Test(Values(dashes).SequenceEqual(["07", "long", "--", "---"]), "literal dashes in a framed value " + bar);
            foreach (string indent in new[] { "", "  ", "    " })
            {
                string[] data = [@"C:\Temp\", "`literal", "e\u0301 + 東京", "👩🏽‍💻", "\u00a00007\u00a0", "1e-12", "<b>&amp;", "=-42", "3/4/2026"];
                string source = string.Join("\r\n", new[] { top, header, rule }
                    .Concat(data.Select((text, i) => Row(" 0" + i + " ", text))).Append(bottom)
                    .Select(line => indent + "\x1b[36m" + line + "\x1b[0m"));
                var expected = data.SelectMany((x, i) => new[] { "0" + i, x }).ToArray();
                Test(Word(source).Descendants("td").Select(x => x.Value).SequenceEqual(expected), "Word literal terminal tokens " + bar);
                Test(Values(source).Skip(2).SequenceEqual(expected), "Excel literal terminal tokens " + bar);
                Test(Automatic.Convert(source, Target.Word)?.Html?.Contains("<table ") == true, "clear framed auto conversion " + bar);
                Test(Automatic.Convert(source, Target.Excel)?.Text.Contains(@"'00" + "\t'C:\\Temp\\\r\n") == true,
                    "path ending at frame boundary " + bar);
            }
        }
        const string md = "# Report 🚀\n## Shipment\n1. **Ready**\n   - SKU 0007\n     - Child\n2. [Help](https://example.invalid/a?x=1&y=2)\n\n```txt\n# Heading?\n│ raw │ box │\n$ echo <x>\n```\n\n| ID | State |\n|---|---|\n| 001 | `A|B` |\n| | empty |";
        var doc = Word(md);
        Test(doc.Element("h1")?.Value == "Report 🚀" && doc.Element("h2")?.Value == "Shipment" &&
            doc.Descendants("li").Count() == 4 && doc.Descendants("strong").Single().Value == "Ready" &&
            (string?)doc.Descendants("a").Single().Attribute("href") == "https://example.invalid/a?x=1&y=2", "mixed Markdown hierarchy");
        Test(doc.Element("pre")?.Value == "# Heading?\n│ raw │ box │\n$ echo <x>" &&
            doc.Descendants("td").Select(x => x.Value).SequenceEqual(["001", "A|B", "", "empty"]), "Markdown blank key, code and escaped text");
        Test(Writer.Make(md, Target.WhatsApp).Text.StartsWith("*Report 🚀*\r\n*Shipment*\r\n1. *Ready*\r\n   - SKU 0007") &&
            Writer.Make(md, Target.Plain).Text.StartsWith("Report 🚀\r\nShipment\r\n1. Ready"), "chat and plain reduction");
        Test(Writer.Make(md, Target.Markdown).Text == md && Writer.Make(md, Target.Original).Text == md, "opt-in literal passthrough");
        Console.WriteLine($"Terminal fidelity checks {total - failed}/{total} passed");
        if (failed > 0) throw new InvalidOperationException("Terminal fidelity regression");
        return total;
    }
}
