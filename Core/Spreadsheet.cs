using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace PasteLens;

// Both variants are built from the same literal values. Never reinterpret the guarded TSV,
// infer a numeric type or turn input into a formula (including ="001").
internal static class Spreadsheet
{
    const string Ns = "urn:schemas-microsoft-com:office:spreadsheet";
    static readonly Regex Coercible = new(
        @"^(?:true|false|[0-9]{1,4}[-/:][0-9]{1,4}([-/:][0-9]{1,4})?([ t][0-9]{1,2}:[0-9]{2}(:[0-9]{2})?)?|[0-9]+([.,][0-9]+)+([eE][+-]?[0-9]+)?%?|[0-9]+(?:[eE][+-]?[0-9]+|%)|[.,][0-9]+%?)$",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    internal static Payload Literal(string clean, List<string> notes)
    {
        var shape = QuotedTsv.Read(clean, out var rows);
        if (shape == QuoteShape.Rectangular)
        {
            notes.Add(@"Quoted fields decoded. TSV shows \n, \t and \\.");
            return Serialize(rows, notes, true);
        }
        if (shape == QuoteShape.Unclear) notes.Add("Unclear quotes. Kept physical rows and tabs.");
        return Serialize(clean.Split('\n').Select(row => row.Split('\t')), notes);
    }

    internal static Payload Structured(Document document)
    {
        static IEnumerable<string[]> Rows(List<Block> blocks)
        {
            foreach (var block in blocks)
            {
                if (block is Grid grid)
                {
                    foreach (var row in grid.Rows)
                        yield return grid.Markdown ? row.Select(v => v.Replace("\\|", "|")).ToArray() : row;
                }
                else if (block is Line line) yield return [line.Source ?? line.Text];
                else foreach (var row in ((Code)block).Text.Split('\n')) yield return [row];
            }
        }
        return Serialize(Rows(document.Blocks), document.Notes);
    }

    static Payload Serialize(IEnumerable<string[]> rows, List<string> notes, bool quoted = false)
    {
        var text = new StringBuilder();
        var data = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n");
        using (var xml = XmlWriter.Create(data, new XmlWriterSettings { OmitXmlDeclaration = true, NewLineHandling = NewLineHandling.None }))
        {
            void Begin(string name) => xml.WriteStartElement("", name, Ns);
            void Attr(string name, string value) => xml.WriteAttributeString("ss", name, Ns, value);
            Begin("Workbook");
            xml.WriteAttributeString("xmlns", "ss", null, Ns);
            Begin("Styles");
            Begin("Style");
            Attr("ID", "Text");
            Begin("NumberFormat");
            Attr("Format", "@");
            xml.WriteEndElement();
            xml.WriteEndElement();
            xml.WriteEndElement();
            Begin("Worksheet");
            Attr("Name", "PasteLens");
            Begin("Table");
            int total = 0;
            foreach (var row in rows)
            {
                if (total != 0) text.Append("\r\n");
                total += row.Length;
                if (row.Length > 128 || total > 20000)
                    throw new ArgumentException("Select at most 128 columns and 20,000 cells.");
                Begin("Row");
                for (int i = 0; i < row.Length; i++)
                {
                    string value = row[i];
                    if (value.Length > 32766) throw new ArgumentException("Choose cells with up to 32,766 characters.");
                    if (quoted && value.AsSpan().Count('\n') > 253)
                        throw new ArgumentException("Choose cells with at most 253 line breaks.");
                    if (!quoted && value.Any(char.IsControl))
                        throw new ArgumentException("Remove control characters inside cells.");
                    string visible = quoted ? QuotedTsv.Display(value) : value;
                    if (visible.Length > 32766)
                        throw new ArgumentException("Guarded fields must fit within 32,766 characters after escaping.");
                    if (i != 0) text.Append('\t');
                    if (value.Length > 0) text.Append('\'').Append(visible);
                    Begin("Cell");
                    Attr("StyleID", "Text");
                    Begin("Data");
                    Attr("Type", "String");
                    if (value.Length > 0 && (quoted || value[0] == ' ' || value[^1] == ' ' || value.Contains("  ", StringComparison.Ordinal)))
                        xml.WriteAttributeString("xml", "space", null, "preserve");
                    xml.WriteString(value);
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
            xml.WriteEndElement();
            xml.WriteEndElement();
        }
        notes.Add("XML stores literal text. TSV may show apostrophes.");
        return new(text.ToString(), null, notes, data.ToString());
    }

    internal static bool NeedsText(string source)
    {
        if (source.Contains('\t')) return true;
        foreach (var range in source.AsSpan().EnumerateLines())
        {
            var value = range;
            int start = 0;
            while (start < value.Length && (char.IsWhiteSpace(value[start]) ||
                char.GetUnicodeCategory(value[start]) == UnicodeCategory.Format)) start++;
            value = value[start..];
            if (value.IsEmpty || value.Contains('|') && value.IndexOfAnyExcept("-:| ") < 0) continue;
            if (value[0] is '=' or '+' or '-' or '@' or '\'' or '＝' or '＋' or '－' or '＠') return true;
            if (value.Length > 1 && value[0] == '0' && char.IsDigit(value[1])) return true;
            if (value.Length >= 16 && value[..16].IndexOfAnyExceptInRange('0', '9') < 0) return true;
            if (Coercible.IsMatch(value.TrimEnd())) return true;
        }
        return false;
    }
}
