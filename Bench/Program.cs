using PasteLens;
using static DispatchFixture;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const string markdown = "# Shipping 🚀\n## Items\n- **Order** 00032\n- See [example](https://example.org/x?a=1&b=2)\n\n";
const string box = "┌────────┬────────┬──────────┐\n│ Client │ Code   │ Stage    │\n├────────┼────────┼──────────┤\n│ Zoë    │ 00071  │ Ready    │\n│ 東京   │ 00072  │ Review   │\n│ Ada    │ 00073  │ Ready    │\n└────────┴────────┴──────────┘";
string large = Table(1100, 130);
string near = Table(260);
static string Dense(int rows, int cols) => string.Join('\n', Enumerable.Repeat(string.Join('\t', Enumerable.Repeat("x", cols)), rows));
var cases = new (string Name, Target Mode, string Input, int Samples)[]{
    ("Markdown",Target.Word,markdown+Table(4),400),
    ("Terminal",Target.Word,box,400),
    ("Terminal",Target.WhatsApp,box,400),
    ("Wide TSV",Target.Excel,string.Concat(Enumerable.Repeat("Zoë\t00232\t-0.25\t=SUM(1,2)\t李\t👨‍👦\n",250)),180),
    ("Near auto limit",Target.Word,near,100),
    ("Near auto limit",Target.Excel,near,100),
    ("Dense 6,000 cells",Target.Excel,Dense(60, 100),60),
    ("Max 20,000 cells",Target.Excel,Dense(200, 100),20),
    ("Large preview",Target.Word,large,25),
    ("Large preview",Target.Plain,large,25),
    ("Malformed inline",Target.Word,new string('[',50000)+new string('*',50000)+new string('`',50000)+new string('<',49000),20),
};
Console.WriteLine($"Runtime {RuntimeInformation.FrameworkDescription} on {RuntimeInformation.OSDescription} {RuntimeInformation.ProcessArchitecture}. Logical CPUs reported by .NET {Environment.ProcessorCount}.");
Console.WriteLine();
Console.WriteLine("| Input | Target | UTF-16 units | Runs | Median ms | P95 ms | Max ms | Allocated KiB/run |");
Console.WriteLine("|---|---|---:|---:|---:|---:|---:|---:|");
long witness = 0;
foreach (var (name, mode, input, n) in cases)
{
    int Work()
    {
        var p = Writer.Make(input, mode);
        return p.Text.Length + (p.SpreadsheetXml == null ? 0 : Encoding.UTF8.GetBytes(p.SpreadsheetXml).Length) +
                (p.Html == null ? 0 : Encoding.UTF8.GetBytes(Writer.ClipboardHtml(p.Html)).Length);
    }
    for (int i = 0; i < Math.Min(n / 2, 30); i++) witness += Work();
    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
    var samples = new double[n];
    long startBytes = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < n; i++)
    {
        long start = Stopwatch.GetTimestamp();
        witness += Work();
        samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
    long bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
    Array.Sort(samples);
    Console.WriteLine($"| {name} | {mode} | {input.Length} | {n} | {samples[n / 2]:F3} | {samples[(int)Math.Ceiling(n * 0.95) - 1]:F3} | {samples[^1]:F3} | {bytes / 1024d / n:F1} |");
}
Console.WriteLine();
Console.WriteLine($"Peak process working set observed {Process.GetCurrentProcess().PeakWorkingSet64 / (1024d * 1024d):F1} MiB. Output length checksum {witness}.");

Worker.Measure(cases);

var nativeHtml = Encoding.UTF8.GetBytes(Writer.ClipboardHtml(Writer.Make(markdown + Table(4), Target.Word).Html!));
var richSample = new Clip(new(1, 1), "Fallback", false, "Synthetic HTML", IncomingHtml: nativeHtml);
for (int i = 0; i < 30; i++) _ = MarkdownSource.FromClipboard(richSample, false);
var richTimes = new double[200];
for (int i = 0; i < richTimes.Length; i++)
{
    long start = Stopwatch.GetTimestamp();
    var result = MarkdownSource.FromClipboard(richSample, false);
    richTimes[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    if (result?.Text.StartsWith("# Shipping 🚀", StringComparison.Ordinal) != true ||
        !result.Text.Contains("| 00000 | Zoë 0 |", StringComparison.Ordinal))
        throw new InvalidOperationException("CF_HTML conversion lost rich source structure");
}
Array.Sort(richTimes);
Console.WriteLine($"Markdown preview CF_HTML {nativeHtml.Length} bytes across {richTimes.Length} runs. Median {richTimes[100]:F3} ms, P95 {richTimes[189]:F3} ms, max {richTimes[^1]:F3} ms.");
