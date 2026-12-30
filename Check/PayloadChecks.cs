using PasteLens;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

internal static class PayloadChecks
{
    public static int Run()
    {
        int count = 0, failures = 0;
        void Test(bool pass, string label)
        {
            count++;
            if (!pass && failures++ < 18) Console.Error.WriteLine("FAIL " + label);
        }
        static XElement Tree(string source) =>
            XElement.Parse("<doc>" + Writer.Make(source, Target.Word).Html!.Replace("&nbsp;", "&#160;") + "</doc>", LoadOptions.PreserveWhitespace);
        var utf8 = new UTF8Encoding(false, true);
        const string header = @"\AVersion:1\.0\r\nStartHTML:(\d{10})\r\nEndHTML:(\d{10})\r\nStartFragment:(\d{10})\r\nEndFragment:(\d{10})\r\n";
        void Envelope(string fragment, string label)
        {
            string raw = Writer.ClipboardHtml(fragment);
            var bytes = utf8.GetBytes(raw);
            var m = Regex.Match(raw, header, RegexOptions.CultureInvariant | RegexOptions.ECMAScript);
            Test(m.Success, "ASCII version and offsets " + label);
            int Offset(int i) => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
            int a = Offset(1), z = Offset(2), b = Offset(3), y = Offset(4);
            Test(a == m.Length && a < b && b <= y && y < z && z == bytes.Length, "absolute offsets " + label);
            string start = utf8.GetString(bytes[a..b]), end = utf8.GetString(bytes[y..z]);
            Test(start.StartsWith("<html>") && start.Contains("charset=utf-8", StringComparison.OrdinalIgnoreCase)
                && start.EndsWith("<body><!--StartFragment-->") && end == "<!--EndFragment--></body></html>", "context " + label);
            Test(utf8.GetString(bytes[b..y]) == fragment && y - b == utf8.GetByteCount(fragment), "fragment bytes " + label);
            Test(!raw.Contains('\0') && raw.Split("<!--StartFragment-->").Length == 2 &&
                raw.Split("<!--EndFragment-->").Length == 2, "markers " + label);
        }
        CultureInfo saved = CultureInfo.CurrentCulture;
        try
        {
            foreach (string locale in new[] { "en-US", "ar-EG", "hi-IN", "tr-TR" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(locale);
                Envelope("", "empty " + locale);
                Envelope("<p>東京 👩🏽‍💻 नमस्ते e\u0301 ☃️ 🇮🇳</p>\r\n<pre>x &amp; y</pre>", "raw UTF-8 " + locale);
            }
        }
        finally { CultureInfo.CurrentCulture = saved; }
        foreach (var (index, source) in new[] {
            "# 配送 🚀\r\n## भेजें\n```txt\r\nA\nB\rC\r\n```",
            "<!--StartFragment-->\n<!--EndFragment-->\nEndHTML:1234567890",
            "|id|name|\r|--|--|\r|A&amp;|Zoë👩🏽‍💻|\r|00001|e\u0301|",
            "# " + new string('界', 120000) + " 👋",
            "```rtf\n{\\rtf1\\ansi\\b <&> \"} \n```",
            "    line 1\n    line 2\n    `tag`",
        }.Index())
        {
            var p = Writer.Make(source, Target.Word);
            Envelope(p.Html!, "source " + index);
            Test(!Regex.IsMatch(p.Html!, @"(?<!\r)\n|\r(?!\n)") && !Regex.IsMatch(p.Text, @"(?<!\r)\n|\r(?!\n)"), "canonical CRLF " + index);
        }
        foreach (string input in new[] {
            "{\\rtf1\\ansi\n# Heading\n[bad](https://example.org)\n\\b **literal**}",
            "  {\\RTF1\\ansi <run>\\par\n[bad](https://example.org)}",
            "<table>\n<tr><td colspan=\"2\">wide\n[bad](https://example.org)\n</td></tr></table>",
            "<TABLE border='1'>\n<tr><td><table>\nA|B\n--|--\n1|2\n</table>\n# Inner\n[bad](https://example.org)\n</td></tr></TABLE>",
            "<div>\n# Heading\n[bad](https://example.org)\n</div>",
            "<table\n<tr><td rowspan=\"2\">left\n# Heading\n[bad](https://example.org)",
            "<?xml version=\"1.0\"?>\n<root>\n[bad](https://example.org)\n</root>",
            "<!DOCTYPE html>\n<html>\n[bad](https://example.org)\n</html>",
            "<!--\n# Heading\n[bad](https://example.org)\n-->",
        })
        {
            var doc = Tree(input);
            Test(!doc.Descendants().Any(e => e.Name.LocalName is "table" or "a" or "h1" or "strong" or "script")
                && doc.Value == input, "inert literal " + input.Split('\n')[0]);
            Test(Writer.Make(input, Target.Plain).Text == input.ReplaceLineEndings("\r\n") &&
                Automatic.Convert(input, Target.Word) == null, "preserve unsupported " + input.Split('\n')[0]);
        }
        const string baseUrl = "https://example.org/";
        foreach (string tail in new[] {
            new string('a', 2049 - baseUrl.Length), new string('α', 4096), "%0aextra", "%0DX", "%00.exe",
            "\U000E0001name", "test\u202Epath", "x\\y", "a\" onclick='x"
        })
        {
            string link = "[label](" + baseUrl + tail + ")";
            Test(!Tree(link).Descendants("a").Any() && Writer.Make(link, Target.Plain).Text == link, "literal suspect URL " + tail.Length);
        }
        foreach (var tail in new[] { new string('a', 2048 - baseUrl.Length), "?x=%20&name=O'Reilly", "δοκιμή/東京" })
        {
            string link = "[Résumé](" + baseUrl + tail + ")";
            var anchor = Tree(link).Descendants("a").SingleOrDefault();
            Test(anchor?.Value == "Résumé" && (string?)anchor.Attribute("href") == baseUrl + tail && anchor.Attributes().Count() == 1,
                "safe URL retained " + tail.Length);
        }
        Test(Automatic.Convert("1. first\n2. second", Target.Word)?.Html?.StartsWith("<ol>") == true,
            "semantic ordered list even if plain fallback is unchanged");
        Test(Automatic.Convert("ordinary paragraph", Target.Word) == null, "native ordinary text");
        Console.WriteLine($"Clipboard payload checks {count - failures}/{count} passed");
        if (failures != 0) throw new InvalidOperationException("Payload regressions");
        return count;
    }
}
