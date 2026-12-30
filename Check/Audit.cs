using PasteLens;
using System.Xml.Linq;
using System.Diagnostics;

// Reproductions from RC1. Each case can be run independently using --audit.
internal static class Audit
{
    public static int Run()
    {
        int passed = 0, failed = 0;
        void Test(string name, Func<bool> run)
        {
            try
            {
                if (run()) { passed++; return; }
                Console.Error.WriteLine($"FAIL {name}");
            }
            catch (Exception error) { Console.Error.WriteLine($"FAIL {name} ({error.GetType().Name})"); }
            failed++;
        }
        static Session Start(Fake f) => new(f, () => f.Time) { Enabled = true };
        Test("clipboard/read saw new copy", () =>
        {
            var f = new Fake { OnRead = x => { x.Version++; x.Text = "# Fresh"; } };
            return !Start(f).Prepare() && f.Text == "# Fresh" && f.Writes == 0;
        });
        Test("clipboard/owner changed without usable sequence", () =>
        {
            var f = new Fake(); var session = Start(f);
            if (!session.Prepare()) return false;
            f.Owner = 200; f.Text = "new owner";
            session.Tick(true);
            return !session.Busy && f.Text == "new owner";
        });
        Test("clipboard/version zero cannot write", () =>
        {
            var f = new Fake { Version = 0 }; return !Start(f).Prepare() && f.Writes == 0;
        });
        Test("clipboard/read exception is fail-open", () =>
        {
            var f = new Fake { OnRead = _ => throw new InvalidOperationException() };
            return !Start(f).Prepare() && f.Writes == 0;
        });
        Test("clipboard/clipboard contention has finite retention", () =>
        {
            var f = new Fake(); var session = Start(f);
            if (!session.Prepare()) return false;
            f.Locked = true; f.Time = 30000; session.Tick(); return !session.Busy;
        });
        Test("clipboard/late caller focus check", () =>
        {
            var f = new Fake { FocusDelay = 20 }; return !Start(f).Prepare() && f.Writes == 0;
        });
        Test("clipboard/repeat in same window refreshes lease without rewriting", () =>
        {
            var f = new Fake(); var session = Start(f);
            if (!session.Prepare()) return false;
            f.Time = 1300; session.Prepare(); f.Time = 1500; session.Tick();
            return session.Busy && f.Writes == 1;
        });
        Test("clipboard/reentrant prepare during read", () =>
        {
            var f = new Fake(); var session = Start(f);
            bool nested = false; f.OnRead = x => { x.OnRead = null; nested = session.Prepare(); };
            return session.Prepare() && !nested && f.Writes == 1;
        });
        Test("clipboard/changed data under same stamp", () =>
        {
            var f = new Fake(); var session = Start(f); if (!session.Prepare()) return false;
            f.Text = "unexpected"; session.Tick(true);
            return f.Text == "unexpected" && !session.Busy;
        });
        Test("clipboard/delayed read never commits after timeout", () =>
        {
            var f = new Fake { Delay = 90 }; return !Start(f).Prepare() && f.Writes == 0;
        });
        Test("clipboard/rapid recopy must not be restored", () =>
        {
            var f = new Fake(); var session = Start(f);
            if (!session.Prepare()) return false;
            f.Text = "# New"; f.Version++; f.Owner = 90;
            if (!session.Prepare()) return false;
            session.Tick(true); return f.Text == "# New";
        });
        Test("clipboard/late reader before expiry", () =>
        {
            var f = new Fake(); var session = Start(f); if (!session.Prepare()) return false;
            f.Time = 1349; session.Tick(); if (f.Text != "Heading") return false;
            f.Time = 1500; session.Tick(); return f.Text == "# Heading";
        });
        Test("clipboard/non-target foreground", () =>
        {
            var f = new Fake { Window = new(9, 3, "powershell", 5) }; return !Start(f).Prepare() && f.Reads == 0;
        });
        Test("clipboard/disabled while reading", () =>
        {
            var f = new Fake(); var session = Start(f); f.OnRead = _ => session.Enabled = false;
            return !session.Prepare() && f.Writes == 0;
        });
        Test("clipboard/no child focus", () =>
        {
            var f = new Fake { Window = new(0, 9, "winword") }; return !Start(f).Prepare() && f.Reads == 0;
        });
        Test("clipboard/licence to convert must not depend on unmatched markers", () =>
        {
            var f = new Fake { Text = "Total ** not closed" }; return !Start(f).Prepare() && f.Writes == 0;
        });
        Test("clipboard/escape commands unsupported", () =>
        {
            var f = new Fake { Text = "# Hello\u001b]0;title\u0007" }; return !Start(f).Prepare() && f.Writes == 0;
        });
        Test("clipboard/invalid UTF-16", () =>
        {
            var f = new Fake { Text = "# Broken\ud800" }; return !Start(f).Prepare() && f.Writes == 0;
        });
        foreach (var v in new[] { "=SUM(1,2)", "000026", "-3.50", "+7", "@formula", "  =1", "'0123", "- 42", "=2*3*4", "=IF(1,\"x\",\"y\")", "0001\t-2\t=3", "- 1\t001\t=4", "\t=1\t", "001234567890123456789012345" })
        {
            string expected = string.Join("\t", v.Split('\t').Select(x => x == "" ? "" : "'" + x));
            Test("excel/manual preserve literal " + v, () => Writer.Make(v, Target.Excel).Text == expected);
            Test("excel/automatic guard " + v, () =>
            {
                var f = new Fake { Window = new(5, 8, "EXCEL", 5), Text = v }; return Start(f).Prepare() && f.Text == expected;
            });
        }
        Test("excel/plain mixed leading zero rows", () =>
        {
            var f = new Fake { Window = new(5, 8, "EXCEL", 5), Text = "ID\n0024\n-3.00\n=9" };
            return Start(f).Prepare() && f.Text == "'ID\r\n'0024\r\n'-3.00\r\n'=9";
        });
        Test("excel/formula after a row break", () =>
        {
            var f = new Fake { Window = new(5, 8, "excel", 5), Text = "a\tb\n001\t=1\n=2" };
            return Start(f).Prepare() && f.Text == "'a\t'b\r\n'001\t'=1\r\n'=2";
        });
        Test("excel/TSV sample from terminal stays literal", () => Writer.Make("Label\tID\n```\t001\n- 1\t=3", Target.Excel).Text == "'Label\t'ID\r\n'```\t'001\r\n'- 1\t'=3");
        Test("excel/plain rows resembling Markdown preserved", () => Writer.Make("- 1\n+ 2\n0003", Target.Excel).Text == "'- 1\r\n'+ 2\r\n'0003");
        Test("excel/no free formula fragments after hostile line breaks", () => Writer.Make("A\tB\u2028=1\u0085+123\n-2\t=@A", Target.Excel).Text.Split('\t', '\r', '\n').All(x => x == "" || x.StartsWith("'")));
        static string Html(string s) => Writer.Make(s, Target.Word).Html!;
        static string Plain(string s) => Writer.Make(s, Target.Plain).Text;
        static string Chat(string s) => Writer.Make(s, Target.WhatsApp).Text;
        static XElement Tree(string s) => XElement.Parse("<doc>" + Html(s).Replace("&nbsp;", "&#160;") + "</doc>", LoadOptions.PreserveWhitespace);
        const string width = "字\tID\ne\u0301\t01\n👩🏽‍💻\t02\n🇮🇳\t03\nx\t04\n界\t05";
        const string aligned = "字 | ID\r\ne\u0301  | 01\r\n👩🏽‍💻 | 02\r\n🇮🇳 | 03\r\nx  | 04\r\n界 | 05";
        Test("table/display width graphemes", () => Plain(width) == aligned);
        Test("table/display width in chat", () => Chat(width) == "```\r\n" + aligned + "\r\n```");
        Test("table/literal astral scalars", () => Tree(width).Descendants("td").Any(x => x.Value == "👩🏽‍💻"));
        Test("table/WhatsApp code must not leak Markdown emphasis", () => Chat("A|B\n---|---\n**X**|1") == "```\r\nA | B\r\nX | 1\r\n```");
        Test("table/invalid rule cannot become cells", () => !Html("A|B\n---|xx\n1|2").Contains("<table"));
        Test("table/adjacent box tables separate", () => Tree("+--+--+\n|A |B |\n+--+--+\n|1 |2 |\n+--+--+\n+--+--+\n|X |Y |\n+--+--+\n|3 |4 |\n+--+--+").Elements("table").Count() == 2);
        Test("table/nested code not parsed as grid", () => !Html("```md\nA|B\n---|---\n1|2\n```").Contains("<table"));
        Test("table/indented code not promoted to table", () => !Html("    key  value\n    foo  1\n    bar  2").Contains("<table"));
        Test("table/escaped pipe in code", () => Tree("a|b\n---|---\n`x|y`|a\\|b").Descendants("td").Select(x => x.Value).SequenceEqual(["x|y", "a|b"]));
        Test("table/double-backtick code", () => Tree("a|b\n---|---\n``x|y``|c").Descendants("td").Count() == 2);
        Test("table/leading spaces in TSV", () => Writer.Make(" A \tB\n 1 \t 002 ", Target.Excel).Text == "' A \t'B\r\n' 1 \t' 002 ");
        Test("table/last empty column preserved", () => Tree("A\tB\tC\n1\t2\t").Descendants("td").Count() == 6);
        Test("table/irregular cells kept and warned", () => Writer.Make("a|b\n---|---\n1|2|3", Target.Word).Notes.Count != 0);
        Test("table/unconfirmed pipes not merged when disabled", () => !Writer.Make("x|y\na|b\nc|d", Target.Word, false).Html!.Contains("<table"));
        Test("table/ragged row after Markdown header not stripped", () => Plain("|x|y|\n|---|---|\n|1|2|3|").Contains("|1|2|3|"));
        Test("table/empty fenced code not erased silently", () => !Start(new Fake { Text = "```\n```" }).Prepare());
        Test("inline/escaped link should not become clickable", () => !Html("\\[x](https://example.org)").Contains("<a "));
        Test("inline/image should not become clickable", () => !Html("![pic](https://example.org/p.png)").Contains("<a "));
        Test("inline/malformed link backslash", () => !Html("[x](https://example.org/a\\b)").Contains("<a "));
        Test("inline/angle quote attribute injection", () => !Html("[x](https://example.org/a\"onclick='x)").Contains("<a "));
        Test("inline/credential link rejected", () => !Html("[x](https://u:p@example.org/)").Contains("<a "));
        Test("inline/markup stays inert", () => !Html("<script>1</script> & <img src=x>").Contains("<img"));
        Test("inline/raw HTML cannot activate embedded link", () => !Html("<script>[x](https://example.org/)</script>").Contains("<a "));
        Test("inline/unclosed code delimiters preserve text", () => Plain("`**literal**") == "`**literal**");
        Test("inline/empty punctuation inert", () => Plain("**** , ** **, 2*3*4") == "**** , ** **, 2*3*4");
        Test("inline/closing heading hashes", () => Plain("## Status ##") == "Status");
        Test("inline/nested list stays nested", () => Tree("- Parent\n  - Child\n    - Grandchild\n- Peer").Descendants("ul").Count() == 3);
        Test("inline/list readable in plain", () => Plain("- Parent\n  - Child\n    - Grandchild\n- Peer") == "• Parent\r\n  • Child\r\n    • Grandchild\r\n• Peer");
        Test("inline/nested ordered children", () => Tree("1. A\n   1. B\n2. C").Descendants("ol").Count() == 2);
        Test("inline/list retains inline code", () => Tree("- `**raw**`").Descendants("code").Single().Value == "**raw**");
        Test("inline/emoji in title", () => Tree("### ❤️").Element("h3")!.Value == "❤️");
        Test("limits/200k Original not subjected to table inference", () =>
        {
            var s = string.Concat(Enumerable.Repeat("a\tb\tc\n", 8000)); return Writer.Make(s, Target.Original).Text == s;
        });
        Test("limits/bounded unclosed HTML and long repeated delimiter", () =>
        {
            string input = new string('[', 70000) + new string('*', 70000) + new string('<', 60000);
            return Html(input).Length < 1000000;
        });
        Console.WriteLine($"RC2 audit {passed} passed, {failed} failed");
        if (failed != 0) throw new InvalidOperationException("Audit regression");
        return passed;
    }
}
