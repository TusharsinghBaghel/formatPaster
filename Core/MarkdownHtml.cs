using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace PasteLens;

public static partial class MarkdownSource
{
    const RegexOptions HtmlRegex = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;
    static readonly Regex Tokens = new(
        """<!--[\s\S]*?-->|</?[a-z][a-z0-9:-]*(?:[^<>'"]|"[^"]*"|'[^']*')*>|[^<]+""", HtmlRegex);
    static readonly Regex TagName = new(@"^</?([a-z][a-z0-9:-]*)", HtmlRegex);
    static readonly Regex Attribute = new(
        """\s+([a-z_:][a-z0-9_.:-]*)(?:\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s"'=<>`]+)))?""", HtmlRegex);
    static readonly Regex Collapsed = new(@"[ \t\r\n\f]+", HtmlRegex);
    static readonly Regex Bold = new(@"(?:^|;)\s*font-weight\s*:\s*(?:bold|[7-9]00)\s*(?:;|$)", HtmlRegex);
    static readonly Regex Italic = new(@"(?:^|;)\s*font-style\s*:\s*italic\s*(?:;|$)", HtmlRegex);
    static readonly Regex PreserveSpace = new(@"white-space\s*:\s*pre", HtmlRegex);
    static readonly Regex UnsupportedStyle = new(@"mso-list\s*:|display\s*:\s*none|visibility\s*:\s*hidden", HtmlRegex);
    static readonly HashSet<string> Tags = new(("div section article main html body header footer p span o:p font " +
        "h1 h2 h3 h4 h5 h6 b strong i em s strike del code pre br hr a ul ol li blockquote " +
        "table caption thead tbody tfoot tr td th colgroup col").Split(' '));
    static readonly HashSet<string> Void = new(["br", "hr", "col"]);
    static readonly HashSet<string> Blocks = new(("div section article main html body header footer p " +
        "h1 h2 h3 h4 h5 h6 pre hr ul ol li blockquote table caption").Split(' '));

    sealed class Element(string name, string? text = null)
    {
        public string Name { get; } = name;
        public string? Text { get; } = text;
        public List<Element> Children { get; } = [];
        public Dictionary<string, string> Attributes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string Get(string key) => Attributes.GetValueOrDefault(key, "");
    }

    static Element? Tree(string html)
    {
        if (html.Length is 0 or > Reader.MaxInput) return null;
        var stack = new Stack<Element>();
        var root = new Element("body");
        stack.Push(root);
        int end = 0, nodes = 0;
        foreach (Match token in Tokens.Matches(html))
        {
            if (token.Index != end || ++nodes > 30000) return null;
            end += token.Length;
            string value = token.Value;
            if (value.StartsWith("<!--", StringComparison.Ordinal))
            {
                // Office conditionals can contain list markers, images or missing text.
                if (value.StartsWith("<!--[if", StringComparison.OrdinalIgnoreCase)) return null;
                continue;
            }
            if (value[0] != '<')
            {
                stack.Peek().Children.Add(new("", WebUtility.HtmlDecode(value)));
                continue;
            }

            var tag = TagName.Match(value);
            string name = tag.Groups[1].Value.ToLowerInvariant();
            if (!Tags.Contains(name)) return null;
            if (value[1] == '/')
            {
                if (value.AsSpan(tag.Length, value.Length - tag.Length - 1).Trim().Length != 0 ||
                    stack.Count < 2 || stack.Pop().Name != name) return null;
                continue;
            }
            var node = new Element(name);
            int position = tag.Length;
            foreach (Match a in Attribute.Matches(value, position))
            {
                if (a.Index != position) return null;
                position += a.Length;
                string val = a.Groups[2].Success ? a.Groups[2].Value :
                    a.Groups[3].Success ? a.Groups[3].Value : a.Groups[4].Value;
                if (!node.Attributes.TryAdd(a.Groups[1].Value, WebUtility.HtmlDecode(val))) return null;
            }
            var tail = value.AsSpan(position, value.Length - position - 1).Trim();
            if (tail.Length > 0 && !tail.SequenceEqual("/")) return null;
            if (node.Attributes.ContainsKey("hidden") || UnsupportedStyle.IsMatch(node.Get("style")) ||
                node.Get("class").Contains("MsoList", StringComparison.OrdinalIgnoreCase)) return null;
            stack.Peek().Children.Add(node);
            if (Void.Contains(name) || tail.SequenceEqual("/")) continue;
            if (stack.Count >= 40) return null;
            stack.Push(node);
        }
        return end == html.Length && stack.Count == 1 ? root : null;
    }

    // Render only supported structure. No attributes from the source are copied except
    // validated link destinations and list numbers. Unknown shapes use Unicode fallback.
    static string? TryConvertHtml(string fragment)
    {
        try
        {
            var root = Tree(fragment);
            if (root == null) return null;
            string result = Flow(root.Children);
            Reader.Validate(result);
            return result.Length == 0 || result.Any(c => char.IsControl(c) && c is not ('\n' or '\t')) ? null : result;
        }
        catch (ArgumentException) { return null; }
        catch (FormatException) { return null; }
    }

    static string Flow(List<Element> children)
    {
        var blocks = new List<string>();
        var inline = new StringBuilder();
        void Flush()
        {
            string text = inline.ToString().Trim();
            if (text.Length != 0) blocks.Add(text);
            inline.Clear();
        }
        foreach (var child in children)
        {
            if (!Blocks.Contains(child.Name)) { inline.Append(InlineHtml(child)); continue; }
            Flush();
            string text = BlockHtml(child);
            if (text.Length != 0) blocks.Add(text);
        }
        Flush();
        return string.Join("\n\n", blocks);
    }

    static string Inlines(Element node, bool table = false) =>
        string.Concat(node.Children.Select(c => InlineHtml(c, table)));

    static string InlineHtml(Element node, bool table = false)
    {
        if (node.Text != null) return Escape(Collapsed.Replace(node.Text, " "));
        string name = node.Name;
        if (PreserveSpace.IsMatch(node.Get("style")) && HasStructuredWhitespace(node)) throw new FormatException();
        if (name == "br") return "<br>";
        if (name == "code")
        {
            string raw = TextOnly(node, false);
            // GFM requires pipe escaping even inside code spans in a table.
            if (table) raw = raw.Replace("|", "\\|");
            return raw.Length == 0 ? "" : CodeFence(raw, true);
        }
        if (name == "o:p" && string.IsNullOrWhiteSpace(TextOnly(node, false))) return "";
        if ((Blocks.Contains(name) && !(table && name is "p" or "div")) ||
            name is "td" or "th" or "tr" or "thead" or "tbody" or "tfoot" or "col" or "colgroup")
            throw new FormatException();
        string inner = Inlines(node, table);
        if (name == "a")
        {
            string url = node.Get("href");
            if (url.Length == 0) return inner;
            if (!Writer.LinkAllowed(url)) return inner + " (" + CodeFence(url, true) + ")";
            return "[" + inner + "](<" + url.Replace("&", "&amp;") + ">)";
        }
        string marker = name is "b" or "strong" || Bold.IsMatch(node.Get("style")) ? "**" :
            name is "i" or "em" || Italic.IsMatch(node.Get("style")) ? "*" :
            name is "s" or "strike" or "del" ? "~~" : "";
        if (marker == "" || string.IsNullOrWhiteSpace(inner)) return inner;
        if (inner.Contains("<br>", StringComparison.Ordinal)) throw new FormatException();
        // Markdown delimiters cannot start or end next to whitespace on the inside.
        int leading = inner.Length - inner.TrimStart().Length, trailing = inner.TrimEnd().Length;
        return inner[..leading] + marker + inner[leading..trailing] + marker + inner[trailing..];
    }

    static string TextOnly(Element element, bool pre)
    {
        var b = new StringBuilder();
        void Walk(Element node)
        {
            if (node.Text != null) { b.Append(node.Text.ReplaceLineEndings("\n")); return; }
            if (pre && node.Name == "br") { b.Append('\n'); return; }
            if (node != element && node.Name is not ("code" or "span" or "b" or "i")) throw new FormatException();
            foreach (var c in node.Children) Walk(c);
        }
        Walk(element);
        return b.ToString();
    }

    static bool HasStructuredWhitespace(Element node) =>
        node.Text is { } text ? text.Contains("  ", StringComparison.Ordinal) || text.AsSpan().IndexOfAny('\t', '\n', '\r') >= 0 :
        node.Children.Any(HasStructuredWhitespace);

    static string BlockHtml(Element node)
    {
        if (node.Name != "pre" && PreserveSpace.IsMatch(node.Get("style")) && HasStructuredWhitespace(node)) throw new FormatException();
        string name = node.Name;
        if (name.Length == 2 && name[0] == 'h' && name[1] is >= '1' and <= '6')
        {
            string content = Inlines(node).Trim();
            if (content.Length == 0) throw new FormatException();
            return new string('#', name[1] - '0') + " " + content;
        }
        return name switch
        {
            "pre" => CodeFence(TextOnly(node, true)),
            "blockquote" => string.Join('\n', Flow(node.Children).Split('\n').Select(x => "> " + x)),
            "ul" or "ol" => ListHtml(node),
            "table" => HtmlTable(node),
            "hr" => "---",
            "li" or "caption" => throw new FormatException(),
            _ => Flow(node.Children)
        };
    }

    static IEnumerable<Element> Meaningful(Element node) =>
        node.Children.Where(x => x.Text == null || !string.IsNullOrWhiteSpace(x.Text));

    static string ListHtml(Element list)
    {
        bool ordered = list.Name == "ol";
        int number = Number(list, "start", 1);
        if (list.Attributes.ContainsKey("reversed")) throw new FormatException();
        var result = new List<string>();
        foreach (var item in Meaningful(list))
        {
            if (item.Name != "li") throw new FormatException();
            var head = item.Children.TakeWhile(n => n.Name is not ("ul" or "ol")).ToList();
            string text = Flow(head);
            if (text.Length == 0) throw new FormatException();
            string prefix = "- ";
            if (ordered)
            {
                number = Number(item, "value", number);
                prefix = (number++).ToString(CultureInfo.InvariantCulture) + ". ";
            }
            string indent = new(' ', Math.Max(4, prefix.Length));
            result.Add(prefix + text.Replace("\n", "\n" + indent));
            foreach (var tail in Meaningful(item).Skip(head.Count(x => x.Text == null || !string.IsNullOrWhiteSpace(x.Text))))
            {
                if (tail.Name is not ("ul" or "ol")) throw new FormatException();
                result.Add("");
                result.Add(indent + ListHtml(tail).Replace("\n", "\n" + indent));
            }
        }
        return string.Join('\n', result);
    }

    static int Number(Element node, string attr, int fallback)
    {
        if (!node.Attributes.TryGetValue(attr, out var text)) return fallback;
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n > 999999) throw new FormatException();
        return n;
    }

    static string HtmlTable(Element table)
    {
        var rows = new List<string[]>();
        bool head = false;
        void ReadRow(Element row, bool header)
        {
            if (row.Name != "tr") throw new FormatException();
            var cells = Meaningful(row).ToArray();
            if (cells.Any(c => c.Name is not ("td" or "th") || Number(c, "colspan", 1) != 1 || Number(c, "rowspan", 1) != 1))
                throw new FormatException();
            if (rows.Count == 0) head = header || cells.All(c => c.Name == "th");
            else if (header || cells.Any(c => c.Name == "th")) throw new FormatException();
            if (cells.Any(c => PreserveSpace.IsMatch(c.Get("style")) && HasStructuredWhitespace(c))) throw new FormatException();
            rows.Add(cells.Select(c => c.Children.Any(n => n.Name is "p" or "div")
                ? string.Join("<br>", Meaningful(c).Select(x => InlineHtml(x, true).Trim()))
                : Inlines(c, true).Trim()).ToArray());
        }
        foreach (var item in Meaningful(table))
        {
            if (item.Name == "colgroup" && Meaningful(item).All(x => x.Name == "col")) continue;
            if (item.Name is "thead" or "tbody" or "tfoot")
                foreach (var row in Meaningful(item)) ReadRow(row, item.Name == "thead");
            else ReadRow(item, false);
        }
        return Table(rows.ToArray(), head);
    }
}
