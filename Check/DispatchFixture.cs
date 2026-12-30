using System.Text;

internal static class DispatchFixture
{
    // Keep the near-limit sample identical in the benchmarks and the portable checks.
    public static string Table(int rows, int extra = 0)
    {
        var builder = new StringBuilder("| ID | Name | Value | Status |\n| --- | --- | --- | --- |\n");
        string suffix = new('x', extra);
        for (int i = 0; i < rows; i++)
            builder.Append(FormattableString.Invariant($"| {i:00000} | Zoë {i} | =1+1 | 新 👩🏽‍💻{suffix} |\n"));
        return builder.ToString();
    }
}
