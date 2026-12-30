namespace PasteLens;

internal enum QuoteShape { None, Rectangular, Unclear }

// Accept quoting only if a field actually encloses a tab or a line break, and the
// decoded rows agree on width. Ordinary quoted single-line text remains literal.
// The input has already passed the common size, line and Unicode checks.
internal static class QuotedTsv
{
    public static QuoteShape Read(string source, out string[][] result)
    {
        result = [];
        if (!source.Contains('"') || !source.Contains('\t')) return QuoteShape.None;
        int position = 0, width = 0, total = 0;
        bool embedded = false, ragged = false;
        var rows = new List<string[]>();
        var fields = new List<string>();
        while (true)
        {
            string value;
            if (position < source.Length && source[position] == '"')
            {
                int start = ++position;
                while (position < source.Length)
                {
                    char c = source[position];
                    if (c == '"')
                    {
                        if (position + 1 == source.Length || source[position + 1] != '"') break;
                        position += 2;
                    }
                    else
                    {
                        if (c is '\t' or '\n') embedded = true;
                        position++;
                    }
                }
                if (position == source.Length || position + 1 < source.Length && source[position + 1] is not ('\t' or '\n'))
                    return QuoteShape.Unclear;
                value = source[start..position].Replace("\"\"", "\"", StringComparison.Ordinal);
                position++;
            }
            else
            {
                int start = position;
                while (position < source.Length && source[position] is not ('\t' or '\n')) position++;
                value = source[start..position];
            }
            // A physical split can only have at least as many fields. The
            // ordinary spreadsheet serializer applies the same limits on fallback.
            if (fields.Count >= 128 || ++total > 20000) return QuoteShape.Unclear;
            fields.Add(value);
            if (position < source.Length && source[position++] == '\t') continue;
            if (width == 0) width = fields.Count;
            ragged |= width != fields.Count;
            rows.Add(fields.ToArray());
            fields.Clear();
            if (position == source.Length)
            {
                if (source[^1] == '\n') rows.Add([""]);
                break;
            }
        }
        if (!embedded) return QuoteShape.None;
        if (width < 2 || ragged) return QuoteShape.Unclear;
        result = rows.ToArray();
        return QuoteShape.Rectangular;
    }

    // The typed payload keeps actual controls. The fallback has exactly one
    // guarded physical field per logical cell. Escape backslashes too, so that a
    // literal backslash + n stays distinguishable from a line break.
    public static string Display(string value) =>
        value.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\t", "\\t");
}
