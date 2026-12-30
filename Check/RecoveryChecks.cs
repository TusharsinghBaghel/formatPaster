using PasteLens;

internal static class RecoveryChecks
{
    public static int Run()
    {
        int tests = 0, errors = 0;
        void Check(bool passed, string label)
        {
            tests++;
            if (!passed && errors++ < 16) Console.Error.WriteLine("FAIL " + label);
        }
        static Session Start(Fake f, Func<bool>? permitted = null) => new(f, () => f.Time, null, permitted) { Enabled = true };
        static bool Settled(Session s) => s.Settled;
        foreach (Focus invalid in new Focus[] { new(1, 32, "winword", 0), new(7, 0, "excel", 32), new(0, 7, "whatsapp", 10) })
        {
            var f = new Fake { Window = invalid, Text = "0001\t=1+1" };
            Check(!Start(f).Prepare() && f.Reads == 0 && f.Writes == 0, "skip incomplete identity " + invalid.Name);
        }
        foreach (bool usePause in new[] { false, true })
        {
            var f = new Fake();
            bool permitted = true;
            var session = Start(f, () => permitted);
            f.OnCommit = _ => { if (usePause) permitted = false; else session.Enabled = false; };
            Check(!session.Prepare() && f.Writes == 0 && f.Text == "# Heading", "commit veto " + usePause);
        }
        foreach (bool after in new[] { false, true })
        {
            var f = new Fake();
            var session = Start(f);
            Check(session.Prepare(), "same owner race setup");
            f.Window = new(42, 53, "excel", 40);
            void Recopy(Fake clipboard)
            {
                clipboard.OnCommit = null;
                clipboard.AfterCommit = null;
                clipboard.Text = "0001\t=2";
                clipboard.Version++;
            }
            if (after) f.AfterCommit = Recopy;
            else f.OnCommit = Recopy;
            int calls = 0;
            var flow = new PasteFlow(session, _ => { calls++; return 0; });
            flow.Relay(new(0, 0x100, 1), true);
            Check(calls == 1 && f.Reads == 1 && f.Text == "0001\t=2" && !session.Busy, "recopy wins when owner is unchanged " + after);
        }
        foreach (bool restore in new[] { false, true })
        {
            var f = new Fake { Window = new(1, 42, "excel", 100), Text = "0001\t=2" };
            var session = Start(f);
            if (restore) Check(session.Prepare(), "failed restore setup");
            f.Fail = WriteState.Failed;
            f.AdvanceOnFailure = true;
            if (restore) session.Tick(true);
            else Check(!session.Prepare(), "failed staging passes through");
            f.Fail = null;
            int before = f.Reads;
            Check(session.TakeNotice() == Warning.WriteFailed && !Settled(session), "unconfirmed state survives notice " + restore);
            Check(!session.Prepare() && f.Reads == before, "failure version blocked " + restore);
            f.Text = "0003\t+4"; f.Version++; f.Owner++;
            Check(Settled(session) && session.Prepare() && f.Text == "'0003\t'+4", "fresh user copy after failure " + restore);
            session.Tick(true);
        }
        var locked = new Fake();
        var stopped = Start(locked);
        Check(stopped.Prepare(), "expired setup");
        locked.Locked = true; locked.Time = 10001;
        stopped.Tick(true);
        Check(!Settled(stopped) && !stopped.Busy && stopped.TakeNotice() == Warning.RestoreExpired, "failed restore blocks preview and shutdown success");
        locked.Locked = false; locked.Version++;
        Check(Settled(stopped), "new copy clears abandoned identity");
        var fwd = new Fake();
        var dispatch = Start(fwd);
        int callsToNext = 0;
        var broken = new PasteFlow(dispatch, _ => { callsToNext++; throw new InvalidOperationException(); });
        bool threw = false;
        nint response = 99;
        try { response = broken.Relay(new(0, 0x100, 1), true); }
        catch (InvalidOperationException) { threw = true; }
        Check(!threw && response == 0 && callsToNext == 1 && fwd.Text == "# Heading" && !dispatch.Busy, "forward failure restores and permits native handling");
        Console.WriteLine($"Recovery checks {tests - errors}/{tests} passed");
        if (errors != 0) throw new InvalidOperationException("Clipboard recovery regressions");
        return tests;
    }
}
