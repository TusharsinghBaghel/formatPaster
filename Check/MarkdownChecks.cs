using PasteLens;
using System.Text;

internal static class MarkdownChecks
{
    public static int Run()
    {
        int count = 0;
        var failures = new List<string>();
        void Check(bool pass, string label) { count++; if (!pass) failures.Add(label); }
        Payload Render(string fragment, string text = "Plain fallback", string formats = "Unicode + HTML")
        {
            var clip = new Clip(new(1, 2), text, false, formats, IncomingHtml: Encoding.UTF8.GetBytes(Writer.ClipboardHtml(fragment)));
            return PreviewContext.Render(clip, Target.Markdown, false, null)!;
        }
        string Output(string html) => Render(html).Text.ReplaceLineEndings("\n");
        const string browser = "<h1>東京 🚀</h1><p>Literal # hi &amp; *stars* <b>Bold</b> <em>word</em>.</p>" +
            "<ul><li>Parent<ol start='3'><li><code>a`b</code></li></ol></li></ul>" +
            "<pre><code>$ echo '&lt;x&gt;'\n```</code></pre><p><a href='https://example.invalid/a(b)?x=1&amp;y=2'>Guide [US]</a></p>";
        string actual = Output(browser);
        Check(actual.Contains("# 東京 🚀\n\n") && actual.Contains("**Bold**") && actual.Contains("*word*") &&
            actual.Contains(@"\*stars\*"), "browser selection and literal markers");
        Check(actual.Contains("- Parent\n\n    3. ``a`b``") && actual.Contains("````\n$ echo '<x>'\n```\n````"), "nested list and code delimiters");
        Check(actual.Contains(@"[Guide \[US\]](<https://example.invalid/a(b)?x=1&amp;y=2>)"), "safe link with parentheses and escaped label");
        const string office = "<!--Start Office--><p class=\"MsoNormal\">ID <span style='font-weight: bold'>0007</span><o:p>&nbsp;</o:p></p>" +
            "<table><colgroup><col><col></colgroup><tbody><tr><th>ID</th><th>State</th></tr>" +
            "<tr><td><p>0007</p></td><td>α | β<br>next</td></tr></tbody></table>";
        actual = Output(office);
        Check(actual.Contains("ID **0007**") && actual.Contains("| ID | State |") && actual.Contains(@"| 0007 | α \| β<br>next |"),
            "Office wrappers and real column boundaries");
        string raw = "ID\tState\n0007\t\"A|B\none\t@two\"";
        var quoted = Writer.Make(raw, Target.Markdown);
        Check(quoted.Text.ReplaceLineEndings("\n").Contains(@"| 0007 | A\|B<br>one\\t@two |") &&
            quoted.Notes.Any(n => n.Contains("tabs")), "quoted TSV line breaks, tabs and pipes");
        string box = "┌────┬─────┐\n│ ID │ Note│\n├────┼─────┤\n│ 07 │x|y  │\n└────┴─────┘";
        Check(Writer.Make(box, Target.Markdown).Text.Contains(@"| 07 | x\|y |"), "terminal grid becomes Markdown");
        string ambiguous = box.Replace("└────┴─────┘", "│    │ more│\n└────┴─────┘");
        Check(Writer.Make(ambiguous, Target.Markdown).Text.Contains(ambiguous.ReplaceLineEndings("\r\n")) &&
            Writer.Make(ambiguous, Target.Markdown).Notes.Count != 0, "wrapped grid preserved visibly");
        const string existing = "# Existing\n- *one*\n\n| A | B |\n|---|---|\n| x | y |\n";
        Check(Writer.Make(existing, Target.Markdown).Text == existing, "existing Markdown unchanged");
        foreach (string html in new[] {
            "<table><tr><td colspan='2'>x</td></tr></table>", "<table><tr><td><table></table></td></tr></table>",
            "<p class='MsoListParagraph' style='mso-list:l0 level1 lfo1'>item</p>",
            "<script>alert('x')</script><p>hidden structure</p>", "<p><b>unterminated",
            "<div style='display:none'>secret</div>", "<p><img src='https://example.invalid/x'></p>",
            new string(' ', 200001)
        })
        {
            var p = Render(html, "# literal <tag> *abc*");
            Check(p.Text.StartsWith("```\r\n# literal <tag> *abc*") && p.Notes.Count != 0 && p.Html == null, "unsupported HTML uses literal fallback");
        }
        var plainRtf = new Clip(new(1, 2), "# literal", false, "Unicode + RTF");
        Check(PreviewContext.Render(plainRtf, Target.Markdown, false, null)!.Text.StartsWith("```"), "RTF-only copy uses literal Unicode");
        Check(PreviewContext.Render(plainRtf, Target.Original, false, null)!.Text == "# literal", "Original still exact Unicode");
        var data = Encoding.UTF8.GetBytes(Writer.ClipboardHtml("<h2>Zoë 🎉</h2>"));
        Check(MarkdownSource.TryFragment([.. data, 0, 0]) == "<h2>Zoë 🎉</h2>", "CF_HTML UTF-8 offsets and native padding");
        byte[] invalid = (byte[])data.Clone();
        int offset = Array.IndexOf(invalid, (byte)0xc3);
        invalid[offset] = 0xff;
        Check(MarkdownSource.TryFragment(invalid) == null, "invalid UTF-8 refused");
        byte[] wrongBoundary = (byte[])data.Clone();
        int index = Encoding.ASCII.GetString(data).IndexOf("StartFragment:", StringComparison.Ordinal) + "StartFragment:".Length;
        Encoding.ASCII.GetBytes(offset.ToString("D10")).CopyTo(wrongBoundary, index);
        Check(MarkdownSource.TryFragment(wrongBoundary) == null, "fragment cannot start in markup text");
        Console.WriteLine($"Markdown conversion checks {count - failures.Count}/{count} passed");
        foreach (string label in failures) Console.Error.WriteLine("FAIL " + label);
        if (failures.Count != 0) throw new InvalidOperationException("Markdown conversion regression");
        return count;
    }
}
