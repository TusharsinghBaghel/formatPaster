using PasteLens;
using System.Diagnostics;
using System.Text;

internal sealed class Worker : IDesktop
{
    public Stamp Current { get; private set; } = new(1, 1);
    public string Process { get; set; } = "winword";
    public string Source { get; set; } = "";
    public Focus Active() => new(1, 20, Process, 10);
    public Clip Read(bool simpleOnly = false, Stamp? expected = null) => new(Current, Source, true, "Unicode");
    public WriteResult Replace(Change change)
    {
        // Marshal the same byte buffers. Excludes HGLOBAL operations, processes, input
        // dispatch and all native clipboard and receiving application time.
        _ = Encoding.Unicode.GetBytes(change.After.Text + "\0");
        _ = Encoding.Unicode.GetBytes(change.Before.Text + "\0");
        var html = change.After.Html ?? change.Before.GeneratedHtml;
        if (html != null) _ = Encoding.UTF8.GetBytes(Writer.ClipboardHtml(html) + "\0");
        var xml = change.After.SpreadsheetXml ?? change.Before.GeneratedSpreadsheetXml;
        if (xml != null) _ = Encoding.UTF8.GetBytes(xml);
        if (change.Deadline?.Expired == true) return new(WriteState.Changed);
        Current = new(Current.Version + 1, 2);
        return new(WriteState.Applied, Current);
    }

    public static void Measure(IEnumerable<(string Name, Target Mode, string Input, int Samples)> cases)
    {
        var stub = new Worker();
        var session = new Session(stub, () => Environment.TickCount64, new ReadBudget()) { Enabled = true };
        Console.WriteLine();
        Console.WriteLine("Simulated paste dispatch including timed worker, format conversion and byte buffers. Restore runs between samples.");
        Console.WriteLine();
        Console.WriteLine("| Input | Target | UTF-16 units | Trials | Prepared | Median ms | P95 ms | Max ms |");
        Console.WriteLine("|---|---|---:|---:|---:|---:|---:|---:|");
        foreach (var (name, mode, input, n) in cases.Where(c => c.Input.Length <= 12000))
        {
            stub.Process = mode == Target.Word ? "winword" : mode.ToString();
            stub.Source = input;
            for (int i = 0; i < 20; i++) { session.Prepare(); session.Tick(true); }
            int prepared = 0;
            var samples = new double[n];
            for (int i = 0; i < n; i++)
            {
                long start = Stopwatch.GetTimestamp();
                bool ok = session.Prepare();
                samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (ok) prepared++;
                session.Tick(true);
                if (session.Busy) throw new InvalidOperationException("Pending lease");
            }
            Array.Sort(samples);
            Console.WriteLine($"| {name} | {mode} | {input.Length} | {n} | {prepared} | {samples[n / 2]:F3} | {samples[(int)Math.Ceiling(n * 0.95) - 1]:F3} | {samples[^1]:F3} |");
        }
    }
}
