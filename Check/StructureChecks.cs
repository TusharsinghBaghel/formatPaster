using PasteLens;
using System.Xml.Linq;

internal static class StructureChecks
{
    public static int Run()
    {
        int n = 0, failed = 0;
        void Expect(bool passed, string name) { n++; if (!passed && failed++ < 15) Console.Error.WriteLine("FAIL " + name); }
        string Render(string text, Target target = Target.Plain) => Writer.Make(text, target).Text;
        XElement Xml(string text) => XElement.Parse("<doc>" + Writer.Make(text, Target.Word).Html!.Replace("&nbsp;", "&#160;") + "</doc>", LoadOptions.PreserveWhitespace);

        var widths = new Dictionary<string, int>
        {
            ["a"] = 1,
            ["e\u0301"] = 1,
            ["ñ"] = 1,
            ["o\u0308\u0301"] = 1,
            ["A\u200d"] = 1,
            ["🟢"] = 2,
            ["👩🏽‍💻"] = 2,
            ["👍🏿"] = 2,
            ["🇮🇳"] = 2,
            ["가"] = 2,
            ["字"] = 2,
            ["あ"] = 2,
            ["界"] = 2,
            ["😀"] = 2,
            ["⚽"] = 2,
            ["1️⃣"] = 2,
            ["❤️"] = 2,
            ["⛳"] = 2,
            ["👨‍👩‍👧‍👦"] = 2,
            ["Ａ"] = 2,
            ["α"] = 1,
            ["東京"] = 4,
            ["a字"] = 3,
            ["🙌a"] = 3,
            ["한글"] = 4,
            ["\u0301"] = 0
        };
        foreach (var (v, size) in widths)
        {
            string input = "abcd\tp\n" + v + "\tq";
            string expected = "abcd | p\r\n" + v + new string(' ', 4 - size) + " | q";
            Expect(Render(input) == expected, "columns " + v);
            Expect(Render(input, Target.WhatsApp) == "```\r\n" + expected + "\r\n```", "chat columns " + v);
            Expect(Xml(input).Descendants("td").ElementAt(2).Value == v, "Word value " + v);
        }
        foreach (string x in new[] { "[safe](https://example.org?q=x&y=z)", "[user](http://example.org/path)" })
        {
            var a = Xml(x).Element("p")?.Element("a");
            Expect(a?.Attribute("href")?.Value == x[(x.IndexOf('(') + 1)..^1], "valid URI");
        }
        foreach (string x in new[]{
            "\\[x](https://example.org)","![foo](https://example.org/1.png)","[x](javascript:alert(1))",
            "[x](file:///C:/dev)","[x](https://u@example.org/)","[x](https://example.org/\\x)","[x](https://example.org/\"bad)",
            "[x](https://example.org/\u202Ehtm)","[x](data:text/html,xx)","[x](https://example.org/>)","[x](https://example.org/<)",
            "<div>[x](https://example.org/)</div>","<script>\n[x](https://example.org/)\n</script>","`[x](https://example.org)`"})
            Expect(!Xml(x).Descendants("a").Any(), "inert link " + x);
        foreach (string x in new[] { "## C#", "## #tag", "### Title ##", "## Title ###  ", "### Name #1" })
        {
            string expected = x.Contains("Title") ? "Title" : x[(x.IndexOf(' ') + 1)..];
            Expect(Render(x) == expected, "heading " + x);
        }
        const string multi = "1. First\n   - child\n     1. sub-item\n   - second\n2. Later\n\n# End";
        var tree = Xml(multi);
        Expect(tree.Elements("ol").Count() == 1, "ordered parent");
        Expect(tree.Element("ol")?.Elements("li").Count() == 2, "ordered peers");
        Expect(tree.Element("ol")?.Element("li")?.Element("ul")?.Elements("li").Count() == 2, "nested bullets");
        Expect(tree.Descendants("ol").Count() == 2 && tree.Descendants("h1").Count() == 1, "nested numbers");
        Expect(Render(multi, Target.WhatsApp).Contains("\r\n   - child\r\n     1. sub-item\r\n"), "chat indentation");
        Expect(Xml("    # Title\n    **bold**\n    - item").Element("pre")?.Value == "    # Title\n    **bold**\n    - item", "indented code");
        Expect(Xml("``this ` stays``").Descendants("code").SingleOrDefault()?.Value == "this ` stays", "two-backtick code");
        Expect(Xml("A | B\n---|---\n``a|b`` | **v**").Descendants("code").SingleOrDefault()?.Value == "a|b", "double code in cell");
        Expect(Xml("A|B\n---|---\n|x|y|").Descendants("td").Count() == 2, "optional outside pipes");
        Expect(Xml("A|B\n---|---\n1|2\n```x|y\nq|r\n```").Descendants("td").Count() == 2, "fence after table");
        Expect(Xml("A|B\n---|---\n1|2\n```x|y\nq|r\n```").Descendants("pre").Any(x => x.Value == "q|r"), "fence kept");
        Expect(Xml("┌──┬──┐\n│a │b │\n├──┼──┤\n│c │d │\n└──┴──┘").Descendants("td").Count() == 2, "box body");
        Expect(Render("│a│b│\n│c│d│", Target.Excel) == "'a\t'b\r\n'c\t'd", "box inference");
        Expect(!Xml("A|B\n---|---\n1|2|3").Descendants("table").Any(), "ragged width");
        Expect(Render("```text\nA | B\n---|---\nx|y\n```") == "A | B\r\n---|---\r\nx|y", "opaque fenced table");
        Expect(!Xml("```\n# heading\n- list\n").Descendants("h1").Any(), "unclosed fence");
        // Vary row count and escaping without reference to the production parser.
        for (int rows = 1; rows <= 64; rows++)
        {
            var data = Enumerable.Range(1, rows).Select(i => $"| 00{i} | key\\\\p{i} | escaped\\\\x\\\\y\\\\z |").ToArray();
            string input = "|ID|Key|Value|\n|--|---|---|\n" + string.Join("\n", data);
            var xml = Xml(input);
            Expect(xml.Descendants("tr").Count() == rows + 1, "row count");
            Expect(xml.Descendants("td").Count() == rows * 3, "cell count");
            Expect(xml.Descendants("td").First().Value == "001", "ID fidelity");
            Expect(xml.Descendants("td").Last().Value == "escaped\\\\x\\\\y\\\\z", "slash fidelity");
        }
        Console.WriteLine($"Structure checks {n - failed}/{n} passed");
        if (failed != 0) throw new InvalidOperationException("StructureChecks regression");
        return n;
    }
}
