using PasteLens;
internal static class Transactions
{
    sealed class Sink : ITransfer
    {
        public readonly List<string> Events = [];
        public readonly HashSet<string> Failures = [];
        public readonly List<string> Current = ["source"];
        bool Event(string id) { Events.Add(id); return !Failures.Contains(id); }
        public bool Clear(bool rollback)
        {
            if (!Event(rollback ? "undo-clear" : "clear")) return false;
            Current.Clear();
            return true;
        }
        public bool Send(Part part, bool rollback)
        {
            string id = (rollback ? "undo-" : "") + part.ToString().ToLowerInvariant();
            if (!Event(id)) return false;
            Current.Add(id);
            return true;
        }
    }
    public static int Run()
    {
        int count = 0;
        void Require(bool passed, string name) { count++; if (!passed) throw new Exception(name); }
        var ok = new Sink();
        Require(Transfer.Commit(ok, Part.Html, null) == WriteState.Applied, "rich commit");
        Require(ok.Events.SequenceEqual(["clear", "private", "html", "text"]), "rich priority");
        var plain = new Sink();
        Require(Transfer.Commit(plain, null, null) == WriteState.Applied, "text commit");
        Require(plain.Current.SequenceEqual(["private", "text"]), "guarded text");
        var locked = new Sink(); locked.Failures.Add("clear");
        Require(Transfer.Commit(locked, Part.Html, null) == WriteState.Unavailable && locked.Current.SequenceEqual(["source"]), "failed clear untouched");
        foreach (var point in new[] { "private", "html", "text" })
            foreach (bool richSource in new[] { false, true })
            {
                var f = new Sink(); f.Failures.Add(point);
                Require(Transfer.Commit(f, Part.Html, richSource ? Part.Html : null) == WriteState.RolledBack, "rollback " + point);
                Require(f.Current.SequenceEqual(richSource ? new[] { "undo-private", "undo-html", "undo-text" } : ["undo-private", "undo-text"]), "no partial output " + point);
            }
        foreach (var point in new[] { "undo-private", "undo-html", "undo-text", "undo-clear" })
        {
            var f = new Sink(); f.Failures.UnionWith(["text", point]);
            Require(Transfer.Commit(f, Part.Html, Part.Html) == WriteState.Failed, "rollback error " + point);
            Require(f.Events.Contains("undo-text"), "last recovery attempt " + point);
        }
        var typed = new Sink();
        Require(Transfer.Commit(typed, Part.Spreadsheet, null) == WriteState.Applied &&
            typed.Current.SequenceEqual(["private", "spreadsheet", "text"]), "spreadsheet before fallback");
        var invalid = new Sink();
        Require(Transfer.Commit(invalid, Part.Text, Part.Private) == WriteState.Unavailable &&
            invalid.Events.Count == 0, "invalid transfer rejected before clear");
        foreach (var point in new[] { "private", "spreadsheet", "text" })
        {
            var test = new Sink(); test.Failures.Add(point);
            Require(Transfer.Commit(test, Part.Spreadsheet, Part.Html) == WriteState.RolledBack &&
                test.Current.SequenceEqual(["undo-private", "undo-html", "undo-text"]), "XML rollback to HTML at " + point);
        }
        foreach (var point in new[] { "html", "text", "undo-spreadsheet" })
        {
            var test = new Sink(); test.Failures.Add(point); test.Failures.Add("text");
            Require(Transfer.Commit(test, Part.Html, Part.Spreadsheet) ==
                    (point == "undo-spreadsheet" ? WriteState.Failed : WriteState.RolledBack) &&
                test.Events.TakeLast(3).SequenceEqual(["undo-private", "undo-spreadsheet", "undo-text"]),
                "spreadsheet rollback and recovery order at " + point);
        }
        var excel = new Fake { Text = "0001\t-10.0\t=2", Window = new(1, 42, "excel", 4) };
        var lease = new Session(excel, () => excel.Time) { Enabled = true };
        Require(lease.Prepare(), "spreadsheet prepared");
        string? xml = excel.LastChange?.After.SpreadsheetXml;
        Require(xml != null && excel.Text == "'0001\t'-10.0\t'=2", "typed and guarded variants");
        excel.Fail = WriteState.RolledBack;
        lease.Tick(true);
        Require(lease.Busy && excel.LastChange!.Before.GeneratedSpreadsheetXml == xml, "preserve exact spreadsheet rollback data");
        excel.Fail = null;
        lease.Tick(true);
        Require(!lease.Busy && excel.Text == "0001\t-10.0\t=2" && excel.LastChange!.After.SpreadsheetXml == null, "successful restore drops generated data");
        var same = new Fake();
        var session = new Session(same, () => same.Time) { Enabled = true };
        same.OnCommit = x => x.Window = x.Window with { Control = 100 };
        Require(!session.Prepare() && same.Writes == 0, "child focus changed");
        same.OnCommit = x => x.Time += 100;
        Require(!session.Prepare() && same.Writes == 0, "late commit");
        same.OnCommit = x => x.Owner++;
        Require(!session.Prepare() && same.Writes == 0, "owner changed during commit");
        same.OnCommit = null; same.Fail = WriteState.RolledBack;
        Require(!session.Prepare() && !session.Busy && session.TakeNotice() == Warning.Recovered, "recovered write");
        same.Fail = null;
        Require(session.Prepare() && same.Html!.Contains("<h1"), "prepared html");
        same.Fail = WriteState.RolledBack; session.Tick(true);
        Require(session.Busy, "rollback receipt supports retry");
        same.Fail = null; session.Tick(true);
        Require(!session.Busy && same.Text == "# Heading", "retry restored source");
        var changedBeforeOpen = new Fake { BeforeOpen = x => { x.Version++; x.Text = "later"; } };
        var noRead = new Session(changedBeforeOpen, () => 0) { Enabled = true };
        Require(!noRead.Prepare() && changedBeforeOpen.Reads == 0, "never materialize a different copy");
        var ownerSwap = new Fake { BeforeOpen = x => x.Owner++ };
        Require(!new Session(ownerSwap, () => 0) { Enabled = true }.Prepare() && ownerSwap.Reads == 0, "refuse owner swap before reading");
        var staged = new Fake();
        Require(!new Session(staged, () => 0) { Enabled = true }.Prepare(staged.Current) && staged.Reads == 0, "manual override honored");
        var bad = new Fake { Fail = WriteState.Failed };
        var failure = new Session(bad, () => 0) { Enabled = true };
        Require(!failure.Prepare() && failure.TakeNotice() == Warning.WriteFailed && !failure.Busy, "critical failure reported");
        var stopped = new Fake();
        var closing = new Session(stopped, () => stopped.Time) { Enabled = true };
        Require(closing.Prepare(), "disable setup");
        closing.Enabled = false; closing.Tick(true);
        Require(stopped.Text == "# Heading" && !closing.Busy, "disable restored");
        var noStamp = new Fake();
        var blocked = new Session(noStamp, () => noStamp.Time) { Enabled = true };
        Require(blocked.Prepare(), "unreadable stamp setup");
        var saved = noStamp.Version;
        noStamp.Version = 0; blocked.Tick(true);
        Require(blocked.Busy && noStamp.Writes == 1, "temporary API error never clobbers");
        noStamp.Version = saved; blocked.Tick(true);
        Require(!blocked.Busy && noStamp.Writes == 2, "version recovered");

        // Deterministically expire between queuing and execution. The work itself must
        // not run if the OS schedules it too late.
        int clockCalls = 0, lateReads = 0;
        var cold = new ReadBudget();
        var late = cold.Run(() => { Interlocked.Increment(ref lateReads); return new object(); },
            new Deadline(() => Interlocked.Increment(ref clockCalls) == 1 ? 0 : 100, 35));
        Require(late == null && cold.LastExit == ReadExit.Timeout, "expired job rejected");
        Require(SpinWait.SpinUntil(() => cold.Run(() => new object(), new Deadline(() => 0, 100)) != null, 5000)
            && lateReads == 0, "expired job never accesses the clipboard");

        // Independent case: a read has already started when the caller's real wait
        // expires. Freeze the injected clock so a delayed scheduler cannot convert this
        // into the separate before-start case covered above.
        using var reached = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var finished = new ManualResetEventSlim();
        var slow = new Fake { OnRead = _ => { reached.Set(); release.Wait(TimeSpan.FromSeconds(10)); finished.Set(); } };
        var perf = new ReadBudget();
        var timed = new Session(slow, () => slow.Time, perf) { Enabled = true };
        Require(!timed.Prepare() && perf.LastExit == ReadExit.Timeout, "slow native reader bypass");
        Require(reached.Wait(TimeSpan.FromSeconds(5)), "slow reader started");
        Require(!timed.Prepare() && slow.Reads == 1 && perf.LastExit == ReadExit.Busy, "no second job while delayed read held");
        slow.Version++; slow.Text = "# Replacement"; release.Set();
        Require(finished.Wait(TimeSpan.FromSeconds(5)), "worker released");
        Require(SpinWait.SpinUntil(() => perf.Run(() => new object(), new Deadline(() => 0, 100)) != null, 5000), "worker quiescent");
        Require(slow.Writes == 0 && slow.Text == "# Replacement" && !timed.Busy, "expired result discarded");
        Require(perf.LastExit == ReadExit.Returned, "successful retry classified");
        Require(perf.Run<object>(() => null, new Deadline(() => 0, 5000)) == null &&
            perf.LastExit == ReadExit.NoResult, "unsupported input classified separately from a timeout");
        Console.WriteLine($"Transaction checks {count} passed");
        return count;
    }
}
