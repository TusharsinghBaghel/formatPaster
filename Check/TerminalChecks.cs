using PasteLens;
using System.Xml.Linq;
internal static class TerminalChecks
{
    public static int Run()
    {
        int count = 0, failures = 0;
        void Require(bool result, string label)
        {
            count++;
            if (!result && failures++ < 15) Console.Error.WriteLine($"FAIL {label}");
        }
        XElement Word(string input) => XElement.Parse("<doc>" + Writer.Make(input, Target.Word).Html!.Replace("&nbsp;", "&#160;") + "</doc>");
        string[] samples = [
            "Name | ID\n-----+-----\nMaya | 001\nZoë  | 002",
            "Name │ ID\n─────┼─────\nMaya │ 001\nZoë  │ 002",
            "Name ┃ ID\n━━━━━╋━━━━━\nMaya ┃ 001\nZoë  ┃ 002",
            "Name ║ ID\n═════╬═════\nMaya ║ 001\nZoë  ║ 002",
            "+------+-----+\n| Name | ID  |\n+======+=====+\n| Maya | 001 |\n| Zoë  | 002 |\n+------+-----+",
            "╭──────┬─────╮\n│ Name │ ID  │\n├──────┼─────┤\n│ Maya │ 001 │\n│ Zoë  │ 002 │\n╰──────┴─────╯",
            "┌──────┬─────┐\n│ Name │ ID  │\n╞══════╪═════╡\n│ Maya │ 001 │\n│ Zoë  │ 002 │\n└──────┴─────┘",
            "┏━━━━━━┳━━━━━┓\n┃ Name ┃ ID  ┃\n┣━━━━━━╋━━━━━┫\n┃ Maya ┃ 001 ┃\n┃ Zoë  ┃ 002 ┃\n┗━━━━━━┻━━━━━┛",
            "Name     ID\n──────   ───\nMaya     001\nZoë      002",
            "Name     ID\n======   ===\nMaya     001\nZoë      002",
            "Name|ID\n:--|--:\nMaya|001\nZoë|002",
            "\u001b[36mName\u001b[0m  ID\n----  ---\nMaya  001\nZoë   002"
        ];
        foreach (var pair in samples.Index())
        {
            var (index, src) = pair;
            foreach (var nl in new[] { "\r\n", "\n", "\r" })
            {
                var s = src.Replace("\n", nl);
                var xml = Word(s);
                Require(xml.Descendants("table").Count() == 1, "single table " + index);
                Require(xml.Descendants("th").Select(c => c.Value).SequenceEqual(["Name", "ID"]), "header " + index);
                Require(xml.Descendants("td").Select(c => c.Value).SequenceEqual(["Maya", "001", "Zoë", "002"]), "body " + index);
                Require(Automatic.Convert(s, Target.Excel)?.Text == "'Name\t'ID\r\n'Maya\t'001\r\n'Zoë\t'002", "Excel " + index);
                Require(Automatic.Convert(s, Target.Word)?.Html?.Contains("<table ") == true, "Word " + index);
                Require(Automatic.Convert(s, Target.WhatsApp)?.Text.StartsWith("```\r\nName | ID") == true, "WhatsApp " + index);
            }
        }
        string prose = "before | note\n| Name | ID |\n| --- | --- |\n| Maya | 001 |";
        Require(Word(prose).Element("p")?.Value == "before | note", "prose detached");
        Require(Word(prose).Descendants("td").Count() == 2, "table after prose");
        string adjacent = "|A|B|\n|-|-|\n|1|2|\n|X|Y|\n|-|-|\n|3|4|";
        Require(Word(adjacent).Descendants("table").Count() == 2, "adjacent Markdown headers");
        Require(Word(adjacent).Descendants("td").Select(x => x.Value).SequenceEqual(["1", "2", "3", "4"]), "adjacent body");
        string broken = "|Name|ID|\n|---|---|\n|Maya|001|\n|truncated|";
        Require(!Word(broken).Descendants("table").Any(), "partial pipe row");
        Require(Automatic.Convert(broken, Target.Word) == null, "partial pipe bypass");
        string ambiguous = "left  right\none   two\nthree four";
        Require(Automatic.Convert(ambiguous, Target.Word) == null, "uncertain use native");
        string mangled = "Name | ID\n-----+----+---\nName | 005";
        Require(!Word(mangled).Descendants("table").Any(), "mismatched separator width");
        string code = "```text\n" + samples[0] + "\n```";
        Require(Word(code).Element("pre")?.Value == samples[0], "opaque terminal code");
        string shell = "printf x | cat\nprintf y | cat\nprintf z | cat";
        Require(Automatic.Convert(shell, Target.Word) == null, "unconfirmed pipe commands");
        string ids = "id\tref\nA-0001\t-2.00\nB-0002\t-0.00";
        Require(Automatic.Convert(ids, Target.Excel)?.Text == "'id\t'ref\r\n'A-0001\t'-2.00\r\n'B-0002\t'-0.00", "tabular preservation");
        string diagram = "┌──────┐\n│ User │──▶ Next\n└──────┘";
        Require(Writer.Make(diagram, Target.Plain).Text == diagram.ReplaceLineEndings("\r\n"), "diagram literal");
        Console.WriteLine($"Terminal checks {count - failures}/{count} passed");
        if (failures != 0) throw new InvalidOperationException("TerminalChecks regression");
        return count;
    }
}
