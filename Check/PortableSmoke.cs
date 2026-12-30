using System.Text;
using System.Xml.Linq;
using PasteLens;

// Also linked into the portable Windows diagnostic. No Win32 APIs, real clipboard,
// real keyboard messages, randomness or scheduler deadlines are involved.
internal static class PortableSmoke
{
    sealed class Local : IDesktop
    {
        public string Text = DispatchFixture.Table(260);
        public Stamp Current { get; private set; } = new(1, 43);
        public Focus Focus = new(1, 2, "EXCEL", 3);
        public Focus Active() => Focus;
        public long Time;
        public int Reads, Writes;
        public bool SlowRead, SlowCommit, Blur;
        public Payload? Staged;
        public Clip? Read(bool simpleOnly = false, Stamp? expected = null)
        {
            if (!simpleOnly || expected != Current) return null;
            Reads++;
            if (SlowRead) Time += 35;
            if (Blur) Focus = Focus with { Control = 5 };
            return new(Current, Text, true, "Synthetic");
        }
        public WriteResult Replace(Change change)
        {
            if (SlowCommit) Time += 35;
            if (change.Before.Stamp != Current || change.Before.Text != Text ||
                change.Target.HasValue && change.Target != Focus || change.Deadline?.Expired == true ||
                change.CanCommit?.Invoke() == false) return new(WriteState.Changed);
            Writes++;
            Staged = change.After;
            Text = change.After.Text;
            Current = new(Current.Version + 1, 37);
            return new(WriteState.Applied, Current);
        }
        public void Recopy()
        {
            Current = new(Current.Version + 1, 43);
            Text = "Synthetic replacement";
        }
    }

    public static void Run(Action<bool, string> check)
    {
        var desktop = new Local();
        string source = desktop.Text;
        Stamp initial = desktop.Current;
        var session = new Session(desktop, () => desktop.Time) { Enabled = true };
        var physical = new HookMessage(0, 0x100, 73);
        int forwards = 0;
        var flow = new PasteFlow(session, message => { if (message == physical) forwards++; return 0; });
        check(source.Length == 10087, "near-limit Excel fixture matches benchmark");
        desktop.SlowRead = true;
        flow.Relay(physical, true);
        check(forwards == 1 && desktop.Reads == 1 && desktop.Writes == 0 && !session.Busy &&
            desktop.Current == initial && desktop.Text == source, "deadline after read forwards once without replacement");
        desktop.SlowRead = false;
        desktop.SlowCommit = true;
        flow.Relay(physical, true);
        check(forwards == 2 && desktop.Reads == 2 && desktop.Writes == 0 && !session.Busy &&
            desktop.Current == initial && desktop.Text == source, "deadline at commit forwards once without replacement");
        desktop.SlowCommit = false;
        desktop.Blur = true;
        flow.Relay(physical, true);
        check(forwards == 3 && desktop.Writes == 0 && desktop.Text == source, "focus change cancels conversion and forwards once");
        desktop.Blur = false;
        flow.Relay(physical, true);
        check(forwards == 4 && desktop.Writes == 1 && session.Busy && desktop.Staged?.SpreadsheetXml != null,
            "next paste stages typed and guarded data");
        XNamespace ns = "urn:schemas-microsoft-com:office:spreadsheet";
        var rows = XElement.Parse(desktop.Staged!.SpreadsheetXml!).Descendants(ns + "Row").ToList();
        check(rows.Count == 262 && rows[^1].Value == "" && rows[1].Descendants(ns + "Data").Select(x => x.Value)
            .SequenceEqual(["00000", "Zoë 0", "=1+1", "新 👩🏽‍💻"]) &&
            rows.All(r => r.Descendants(ns + "Data").All(d => (string?)d.Attribute(ns + "Type") == "String") &&
                r.Descendants(ns + "Cell").All(c => c.Attribute(ns + "Formula") == null)) &&
            desktop.Text.Contains("'00000\t'Zoë 0\t'=1+1\t'新 👩🏽‍💻"), "literal strings and guarded formula text");
        flow.Relay(physical, true);
        check(forwards == 5 && desktop.Writes == 1, "rapid repeat reuses the pending output");
        session.Tick(true);
        check(desktop.Text == source && desktop.Writes == 2 && session.Settled, "original restored after a controlled paste");
        flow.Relay(physical, true);
        desktop.Recopy();
        session.Tick(true);
        check(forwards == 6 && desktop.Writes == 3 && desktop.Text == "Synthetic replacement" && session.Settled,
            "fresh copy wins the restoration race");
        desktop.Focus = desktop.Focus with { Name = "unknown" };
        int before = desktop.Reads;
        flow.Relay(physical, true);
        check(forwards == 7 && desktop.Reads == before && desktop.Writes == 3, "unknown target passes through without reading");
        var html = Writer.Make("# 東京 🚀\r\n- Parent\r\n  - **Child**\r\n```\r\n<code>\r\n```", Target.Word).Html!;
        byte[] bytes = Encoding.UTF8.GetBytes(Writer.ClipboardHtml(html));
        var header = Encoding.ASCII.GetString(bytes, 0, 105).Split("\r\n");
        int start = int.Parse(header[3].Split(':')[1], System.Globalization.CultureInfo.InvariantCulture);
        int end = int.Parse(header[4].Split(':')[1], System.Globalization.CultureInfo.InvariantCulture);
        check(Encoding.UTF8.GetString(bytes, start, end - start) == html && html.Contains("<h1 ") &&
            html.Contains("<ul><li>Parent<ul><li>") && html.Contains("<pre>&lt;code&gt;</pre>"),
            "Unicode Word fragment includes heading, nested list and escaped code");
    }

    public static int Run()
    {
        int passed = 0;
        Run((ok, label) => { if (!ok) throw new InvalidOperationException(label); passed++; });
        Console.WriteLine($"Portable smoke checks {passed} passed");
        return passed;
    }
}
