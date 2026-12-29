using PasteLens;
internal static class HookChecks
{
    public static int Run()
    {
        int count = 0;
        void Require(bool value, string why) { if (!value) throw new Exception(why); count++; }
        HookMessage data = new(0, 0x100, 431);
        foreach (string name in new[] { "winword", "excel", "notepad", "whatsapp", "unknown" })
            foreach (string scenario in new[] { "accept", "swallow", "off", "failed-read", "late", "paused", "unsupported", "staged", "locked", "focus", "recopy", "rollback", "blocked-undo", "reenter", "new-while-confirming", "skip", "manual" })
            {
                var f = new Fake { Window = new(10, 42, name, 100), Text = "|A|B|\n|---|---|\n|001|=1|" };
                string source = f.Text;
                var session = new Session(f, () => f.Time, null, () => scenario != "paused") { Enabled = scenario != "off" };
                if (scenario == "failed-read") f.OnRead = _ => throw new Exception();
                if (scenario == "late") f.Delay = 120;
                if (scenario == "unsupported") f.Simple = false;
                if (scenario == "locked") f.Locked = true;
                if (scenario == "focus") f.OnRead = x => x.Window = x.Window with { Control = 101 };
                if (scenario == "recopy") f.OnRead = x => { x.Owner++; x.Text = "new"; x.Version++; };
                if (scenario == "rollback") f.Fail = WriteState.RolledBack;
                int calls = 0;
                bool suppressed = scenario is "swallow" or "blocked-undo" or "new-while-confirming";
                PasteFlow? flow = null;
                flow = new(session, e =>
                {
                    calls++;
                    Require(e == data, "event unchanged");
                    if (scenario == "new-while-confirming") { f.Version++; f.Text = "new"; }
                    if (scenario == "blocked-undo") f.Locked = true;
                    if (scenario == "reenter" && calls == 1)
                    {
                        int reads = f.Reads;
                        flow!.Relay(data, true);
                        Require(reads == f.Reads, "no nested clipboard read");
                    }
                    return suppressed ? 71 : 0;
                });
                var result = flow.Relay(data, scenario != "skip", scenario is "staged" or "manual" ? f.Current : null);
                Require(result == (suppressed ? 71 : 0), "forward exact result");
                Require(calls == (scenario == "reenter" ? 2 : 1), "exactly one call per physical event");
                if (scenario == "swallow") Require(f.Text == source && !session.Busy, "restore immediately on downstream suppression");
                if (scenario == "new-while-confirming") Require(f.Text == "new" && !session.Busy, "newer copy wins on suppression");
                if (name == "unknown" || scenario is "off" or "staged" or "manual" or "skip" or "paused") Require(f.Reads == 0, "no unrelated access");
                if (name != "unknown" && scenario == "accept") Require(f.Writes == 1 && session.Busy, "prepared expected target");
                if (name != "unknown" && scenario == "blocked-undo") Require(session.Busy, "restore retry");
                f.Locked = false; f.Time = 2000; session.Tick();
                string expected = (scenario == "recopy" && name != "unknown" || scenario == "new-while-confirming") ? "new" : source;
                Require(!session.Busy && f.Text == expected, "event settled " + scenario + " " + name);
            }
        Console.WriteLine($"Hook flow checks {count} passed");
        return count;
    }
}
