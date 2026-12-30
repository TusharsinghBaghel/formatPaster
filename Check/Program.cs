if (args is ["--local-model"]) return await AssistChecks.Benchmark();
var suites = new Dictionary<string, Func<int>>
{
    ["--baseline"] = Baseline.Run,
    ["--audit"] = Audit.Run,
    ["--transactions"] = Transactions.Run,
    ["--portable"] = PortableSmoke.Run,
    ["--assist"] = AssistChecks.Run,
    ["--hook"] = HookChecks.Run,
    ["--races"] = RaceChecks.Run,
    ["--recovery"] = RecoveryChecks.Run,
    ["--preview"] = PreviewChecks.Run,
    ["--focus"] = FocusChecks.Run,
    ["--spreadsheet"] = SpreadsheetChecks.Run,
    ["--typed"] = TypedChecks.Run,
    ["--quoted"] = QuotedCells.Run,
    ["--markdown"] = MarkdownChecks.Run,
    ["--payload"] = PayloadChecks.Run,
    ["--frames"] = FrameChecks.Run,
    ["--structure"] = StructureChecks.Run,
    ["--terminal"] = TerminalChecks.Run,
    ["--fidelity"] = TerminalIntegrity.Run,
    ["--boundaries"] = BoundaryChecks.Run
};
if (args.Any(arg => !suites.ContainsKey(arg)))
{
    Console.Error.WriteLine("Select one or more suites, or omit arguments for all. " + string.Join(" ", suites.Keys));
    return 2;
}
int total = 0;
foreach (var (key, run) in suites)
    if (args.Length == 0 || args.Contains(key)) total += run();
Console.WriteLine($"Total {total} passed");
return 0;
