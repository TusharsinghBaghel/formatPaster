using System.Globalization;

namespace PasteLens;

// Clipboard TSV is intentionally text-only. Never auto-build an Excel formula (including
// ="001"). Prefix all nonempty fields, not just a list of known formula starters.
internal static class Spreadsheet
{
    internal static string Cell(string value)
    {
        if (value.Length > 32766 || value.AsSpan().IndexOfAnyInRange('\0','\u001f')>=0 || value.AsSpan().IndexOfAnyInRange('\u007f','\u009f')>=0)
            throw new ArgumentException("Excel cell too long or contains control characters. Use a smaller, plain selection.");
        return value.Length == 0 ? "" : "'" + value;
    }

    internal static string Literal(string source)
    {
        string[] lines = source.ReplaceLineEndings("\n").Split('\n');
        int total = 0;
        for (int row = 0; row < lines.Length; ++row)
        {
            int width = lines[row].AsSpan().Count('\t') + 1;
            total += width;
            if (width > 128 || total > 20000)
                throw new ArgumentException("Select at most 128 columns and 20,000 cells.");
            lines[row] = string.Join("\t", lines[row].Split('\t').Select(Cell));
        }
        return string.Join("\r\n", lines);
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
            if (value.IsEmpty) continue;
            if (value[0] is '=' or '+' or '-' or '@' or '\'' or '＝' or '＋' or '－' or '＠') return true;
            if (value.Length > 1 && value[0] == '0' && char.IsDigit(value[1])) return true;
            if (value.Length >= 16 && value[..16].IndexOfAnyExceptInRange('0', '9') < 0) return true;
        }
        return false;
    }
}
