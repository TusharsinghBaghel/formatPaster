using PasteLens;

internal static class PreviewChecks
{
    public static int Run()
    {
        int count = 0, failures = 0;
        void Verify(bool passed, string name)
        {
            count++;
            if (!passed && failures++ < 16) Console.Error.WriteLine("FAIL " + name);
        }
        static Func<nint, Stamp, bool> Origin(Fake f)
        {
            var context = PreviewContext.Capture(f, f.Window.Window);
            return (window, stamp) => context.Matches(f, window, stamp);
        }
        var protectedApp = new Fake { FailFocus = true };
        var plain = PreviewContext.Capture(protectedApp, protectedApp.Window.Window);
        Verify(plain.Profile == Target.Plain && plain.Matches(protectedApp, protectedApp.Window.Window, protectedApp.Current), "explicit protected window fallback");
        protectedApp.FailFocus = false;
        Verify(!plain.Matches(protectedApp, protectedApp.Window.Window, protectedApp.Current), "reject changing focus metadata");
        foreach (var (name, target) in new[] { ("WINWORD", Target.Word), ("excel", Target.Excel), ("Notepad", Target.Plain),
            ("whatsapp", Target.WhatsApp), ("Browser", Target.Plain), ("cmd", Target.Plain) })
        {
            var f = new Fake { Window = new(1, 42, name, 2) };
            Verify(PreviewContext.Capture(f, 1).Profile == target && f.Reads == 0, "manual profile " + name);
        }
        foreach (var mode in new[] { "same", "child", "process", "host", "different window", "focus API unavailable", "recopy", "owner", "version unavailable" })
        {
            var f = new Fake();
            var matches = Origin(f);
            var stamp = f.Current;
            switch (mode)
            {
                case "child": f.Window = f.Window with { Control = 99 }; break;
                case "process": f.Window = f.Window with { Process = 423 }; break;
                case "host": f.Window = f.Window with { Name = "OtherApp" }; break;
                case "different window": f.Window = f.Window with { Window = 3 }; break;
                case "focus API unavailable": f.FailFocus = true; break;
                case "recopy": f.Version++; break;
                case "owner": f.Owner++; break;
                case "version unavailable": f.Version = 0; break;
            }
            Verify(matches(f.Window.Window, stamp) == (mode == "same") && f.Reads == 0, "preview origin " + mode);
        }
        foreach (var mode in new[] { "idle", "before pause", "active", "restore lock", "restore rollback", "restore failure", "recopy during restore", "recopy after restore", "reentrant", "expired" })
        {
            var f = new Fake();
            var session = new Session(f, () => f.Time) { Enabled = true };
            if (mode is not ("idle" or "before pause")) Verify(session.Prepare(), "setup " + mode);
            var requested = f.Current;
            void Recopy(Fake x) { x.Version++; x.Text = "# Fresh"; }
            switch (mode)
            {
                case "before pause": Recopy(f); break;
                case "restore lock": f.Locked = true; break;
                case "restore rollback": f.Fail = WriteState.RolledBack; break;
                case "restore failure": f.Fail = WriteState.Failed; break;
                case "recopy during restore": f.OnCommit = Recopy; break;
                case "recopy after restore": f.AfterCommit = Recopy; break;
                case "reentrant":
                    f.OnCommit = x => Verify(session.ForPreview(x.Current) == null, "reentrant handoff");
                    break;
                case "expired": f.Time = 12000; break;
            }
            var receipt = session.ForPreview(requested);
            Verify(mode is "idle" or "active" or "reentrant" ? receipt == f.Current && f.Text == "# Heading" :
                receipt == null, "preview handoff " + mode);
            if (mode.StartsWith("recopy") || mode == "before pause")
                Verify(f.Text == "# Fresh", "fresh data wins " + mode);
        }
        string prefix = new('x', 23999);
        foreach (string unit in new[] { "❤️", "👍🏽", "👩🏽‍💻", "e\u0301", "🇮🇳", "\r\n", "क\u093f" })
        {
            string source = prefix + unit + "s";
            Verify(PreviewContext.VisibleText(source) == prefix + "\r\n… preview truncated", "whole grapheme at cutoff " + unit);
        }
        foreach (var sequence in new[] { "👩🏽‍💻", "🇮🇳", "👍🏽", "1️⃣", "e\u0301\u0301" })
        {
            bool ok = true;
            for (int i = 1; i < sequence.Length; i++)
            {
                string leading = new('x', 24000 - i);
                ok &= PreviewContext.VisibleText(leading + sequence + "x") == leading + "\r\n… preview truncated";
            }
            Verify(ok, "every interior cutoff " + sequence);
        }
        Verify(PreviewContext.VisibleText(prefix + "y") == prefix + "y", "full-length preview");
        Verify(PreviewContext.VisibleText(prefix + "yz") == prefix + "y\r\n… preview truncated", "ASCII truncation");
        foreach (var mode in new[] { Target.Excel, Target.Word, Target.WhatsApp, Target.Plain, Target.Markdown, Target.Original })
        {
            string firstSource = mode == Target.Excel ? "0001\t=1+1" : "# Topic";
            var first = Writer.Make(firstSource, mode);
            var stamp = new Stamp(123, 42);
            var fallback = new Clip(stamp, first.Text, false, "PasteLens");
            var previous = new StagedFormat(stamp, mode);
            Payload? TryAgain(Clip clip, Target target) => PreviewContext.Render(clip, target, true, previous);
            Verify(TryAgain(fallback, mode) == null, "no second pass on " + mode);
            Verify(TryAgain(fallback with { Stamp = new Stamp(124, 42) }, mode) != null, "fresh version " + mode);
            Verify(TryAgain(fallback with { Stamp = new Stamp(123, 43) }, mode) != null, "changed owner " + mode);
            Verify(TryAgain(fallback, mode == Target.Plain ? Target.Original : Target.Plain) != null, "manual override " + mode);
        }
        Console.WriteLine($"Preview checks {count - failures}/{count} passed");
        if (failures != 0) throw new InvalidOperationException("Preview regression");
        return count;
    }
}
