using PasteLens;

internal static class FocusChecks
{
    public static int Run()
    {
        int count = 0, errors = 0;
        void Check(bool condition, string label)
        {
            count++; if (!condition && errors++ < 16) Console.Error.WriteLine("FAIL " + label);
        }
        var probes = new (string? Top, string? Child, int Gui, long? Style, bool Expected)[] {
            ("#32770", "Edit", 0, 0, false),
            ("#32768", "Edit", 0, 0, false),
            ("OpusApp", "Edit", 0, 0x20, false),
            ("XLMAIN", "RichEdit20W", 0, 0x50210020, false),
            ("Main", "WindowsForms10.EDIT.app.0.a", 0, 0x20, false),
            ("Main", "edit", 0, 0x20, false),
            ("Main", "#32770", 0, 0x20, false),
            ("OpusApp", "_WwG", 0, null, false),
            (null, "Edit", 0, 0, false),
            ("Notepad", null, 0, 0, false),
            ("OpusApp", "_WwG", 2, 0, false),
            ("OpusApp", "_WwG", 4, 0, false),
            ("XLMAIN", "EXCEL7", 8, 0, false),
            ("XLMAIN", "EXCEL7", 16, 0, false),
            ("Notepad", "Edit", 1, 0, true),
            ("Notepad", "RichEditD2DPT", 0, 0x500010c4, true),
            ("XLMAIN", "EXCEL7", 0, 0x20, true),
            ("OpusApp", "_WwG", 0, 0, true),
            ("ApplicationFrameWindow", "Windows.UI.Core.CoreWindow", 0, 0x20, true),
        };
        foreach (var (top, child, flags, style, expected) in probes)
        {
            var f = new Fake();
            bool allowed = FocusPolicy.Allowed(top, child, flags, style);
            if (!allowed) f.Window = default;
            var session = new Session(f, () => f.Time) { Enabled = true };
            int calls = 0;
            var flow = new PasteFlow(session, _ => { calls++; return 0; });
            flow.Relay(new(0, 0x100, 1), true);
            Check(calls == 1 && f.Reads == (expected ? 1 : 0) && f.Writes == (expected ? 1 : 0),
                "field " + top + " / " + child + " / " + flags);
            session.Tick(true);
        }
        foreach (int flags in new[] { 0, 1, 2, 0x10, 0x12, 0x20, 0x80, 0x90, 0xff })
        {
            int queries = 0;
            bool intent = Shortcut.Matches(86, flags, key => { queries++; return key == 17; });
            Check(flags <= 1 ? intent && queries > 0 : !intent && queries == 0, "physical flags " + flags);
        }
        Console.WriteLine($"Focus and intent checks {count - errors}/{count} passed");
        if (errors != 0) throw new InvalidOperationException("Focus or intent regression");
        return count;
    }
}
