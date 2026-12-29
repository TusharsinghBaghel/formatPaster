using System.Globalization;
using System.Text;

namespace PasteLens;

// Estimate terminal cells, not UTF-16 code units. Width is an approximation for proportional
// fonts and fonts with language-dependent ambiguous character widths.
internal static class Columns
{
    public static int Measure(string text)
    {
        if (Ascii.IsValid(text)) return text.Length;
        int width = 0;
        ReadOnlySpan<char> tail = text;
        while (!tail.IsEmpty)
        {
            int length = StringInfo.GetNextTextElementLength(tail);
            var element = tail[..length];
            tail = tail[length..];
            int cells = 0;
            foreach (Rune rune in element.EnumerateRunes())
            {
                if (rune.Value is 0xFE0F or 0x20E3 && cells != 0) { cells = 2; continue; }
                if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
                    or UnicodeCategory.Format or UnicodeCategory.Control) continue;
                cells = Math.Max(cells, Wide(rune.Value) ? 2 : 1);
            }
            width += cells;
        }
        return width;
    }

    static bool Wide(int cp) => cp is
        >= 0x1100 and <= 0x115F or 0x2329 or 0x232A or
        >= 0x2E80 and <= 0xA4CF and not 0x303F or
        >= 0xAC00 and <= 0xD7A3 or >= 0xF900 and <= 0xFAFF or
        >= 0xFE10 and <= 0xFE19 or >= 0xFE30 and <= 0xFE6F or
        >= 0xFF01 and <= 0xFF60 or >= 0xFFE0 and <= 0xFFE6 or
        >= 0x16FE0 and <= 0x18DFF or >= 0x1AFF0 and <= 0x1B2FF or
        >= 0x1F000 and <= 0x1FAFF or >= 0x20000 and <= 0x3FFFD or
        0x231A or 0x231B or >= 0x23E9 and <= 0x23EC or 0x23F0 or 0x23F3 or
        0x25FD or 0x25FE or 0x2614 or 0x2615 or >= 0x2648 and <= 0x2653 or
        0x267F or 0x2693 or 0x26A1 or 0x26AA or 0x26AB or 0x26BD or 0x26BE or
        0x26C4 or 0x26C5 or 0x26CE or 0x26D4 or 0x26EA or 0x26F2 or 0x26F3 or
        0x26F5 or 0x26FA or 0x26FD or 0x2705 or 0x270A or 0x270B or 0x2728 or
        0x274C or 0x274E or >= 0x2753 and <= 0x2755 or 0x2757 or
        >= 0x2795 and <= 0x2797 or 0x27B0 or 0x27BF or 0x2B1B or 0x2B1C or 0x2B50 or 0x2B55;

    public static string Align(string[][] rows)
    {
        int columns = rows[0].Length;
        int[] widths = new int[columns];
        int[,] lengths = new int[rows.Length, columns];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < columns - 1; c++)
            {
                int length = Measure(rows[r][c]);
                lengths[r, c] = length;
                widths[c] = Math.Max(widths[c], length);
            }
        // A single enormous field should not cause megabytes of whitespace.
        var result = new StringBuilder();
        for (int r = 0; r < rows.Length; r++)
        {
            if (r > 0) result.Append('\n');
            for (int c = 0; c < columns; c++)
            {
                if (c > 0) result.Append(" | ");
                result.Append(rows[r][c]);
                if (c < columns - 1 && widths[c] <= 64)
                    result.Append(' ', widths[c] - lengths[r, c]);
            }
        }
        return result.ToString();
    }
}
