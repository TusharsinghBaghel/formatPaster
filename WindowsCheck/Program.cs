using PasteLens;
using PasteLens.Ai;
using System.Runtime.InteropServices;
using System.Text;

namespace PasteLens.NativeTests;
// These checks are intentionally separate from the tray executable. They never install a
// keyboard hook, inject input, start Office, inspect existing clipboard data or send a message.
internal static class Program
{
    const string Source = "# 東京 🚀\r\n|ID|Note|\r\n|---|---|\r\n|0001|=1+1|";
    static int passed;
    static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
        passed++;
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args is ["--help"])
        {
            Console.WriteLine("PasteLens.Checks.exe runs synthetic preview and conversion checks. Use --clipboard only for an empty disposable Windows clipboard.");
            return 0;
        }
        if (args.Length > 1 || args.Length == 1 && args[0] is not ("--ui" or "--clipboard"))
        {
            Console.WriteLine("Run --ui for a synthetic preview, or --clipboard for a native test on an empty disposable clipboard.");
            return 2;
        }
        try
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 0 || args[0] == "--ui")
            {
                PortableSmoke.Run(Require);
                Ui();
                AiPreview();
            }
            else
            {
                using var owner = new Control { Visible = false };
                if (!ClipboardChecks(new Desktop(owner.Handle), owner.Handle)) return 3;
            }
            Console.WriteLine($"{passed} checks passed. No Office or chat application was exercised.");
            return 0;
        }
        catch (InvalidOperationException e)
        {
            Console.Error.WriteLine("FAIL " + e.Message);
            return 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("FAIL " + e.GetType().Name);
            return 1;
        }
    }

    static IEnumerable<Control> All(Control parent)
    {
        foreach (Control item in parent.Controls)
        {
            yield return item;
            foreach (var child in All(item)) yield return child;
        }
    }

    // A private in-memory adapter ensures UI-only checks can never touch the real clipboard.
    sealed class UiDesktop : IDesktop
    {
        public Stamp Current { get; set; } = new(1, 1);
        public int Writes;
        public Focus Active() => throw new InvalidOperationException("Unexpected focus probe");
        public Clip? Read(bool simpleOnly = false, Stamp? expected = null) => throw new InvalidOperationException("Unexpected read");
        public WriteResult Replace(Change change)
        {
            if (change.Before.Stamp != Current || change.CanCommit?.Invoke() == false) return new(WriteState.Changed);
            Writes++;
            Current = new(Current.Version + 1, 1);
            return new(WriteState.Applied, Current);
        }
    }

    static void Ui()
    {
        var desktop = new UiDesktop();
        var area = Screen.PrimaryScreen!.WorkingArea;
        var point = new Point(area.Right - 1, area.Bottom - 1);
        using var panel = new Preview(desktop, new(desktop.Current, Source, true, "Synthetic"), Target.Word, point);
        panel.Show();
        Application.DoEvents();
        var controls = All(panel).ToList();
        var combo = controls.OfType<ComboBox>().Single();
        var body = controls.OfType<TextBox>().Single();
        var status = controls.OfType<Label>().Single();
        var copy = controls.OfType<Button>().Single(b => ReferenceEquals(panel.AcceptButton, b));
        var cancel = controls.OfType<Button>().Single(b => ReferenceEquals(panel.CancelButton, b));
        Require(panel.Visible && !panel.Modal && !panel.ShowInTaskbar && !panel.MaximizeBox, "compact modeless preview");
        Require(area.Contains(panel.Bounds), "preview fits primary work area");
        Require(combo.AccessibleName == "Destination" && body.ReadOnly && body.AccessibleName != null, "named keyboard controls");
        using var password = new TextBox { UseSystemPasswordChar = true };
        Require(Desktop.AllowedSurface(panel.Handle, body.Handle, 0), "normal edit field permits formatting");
        Require(!Desktop.AllowedSurface(panel.Handle, password.Handle, 0), "synthetic password edit field is excluded");
        Require(combo.SelectedIndex == (int)Target.Word && body.Text.StartsWith("東京 🚀"), "Word plain fallback");
        var html = controls.OfType<CheckBox>().Single(c => c.Text.Contains("HTML"));
        var infer = controls.OfType<CheckBox>().Single(c => c != html);
        Require(Control.IsMnemonic('i', infer.Text) && Control.IsMnemonic('h', html.Text) &&
            Control.IsMnemonic('r', copy.Text) && Control.IsMnemonic('c', cancel.Text), "keyboard mnemonics");
        Require(status.LiveSetting == System.Windows.Forms.Automation.AutomationLiveSetting.Polite && copy.AccessibleDescription != null,
            "status announcement and replacement description");
        Require(combo.TabIndex < body.TabIndex && infer.TabIndex < html.TabIndex && copy.TabIndex < cancel.TabIndex, "tab order");
        html.Checked = true;
        Require(body.Text.Contains("<h1 ") && body.Text.Contains("<table ") && body.AccessibleName == "Generated Word HTML", "generated HTML source");
        combo.SelectedIndex = (int)Target.Excel;
        Require(!html.Visible && body.Text.Contains("'0001\t'=1+1"), "guarded cells");
        Require(status.Text.Contains("XML") && body.AccessibleName == "Guarded tab-separated fallback", "spreadsheet representation explained");
        combo.SelectedIndex = (int)Target.WhatsApp;
        Require(body.Text.StartsWith("*東京 🚀*") && body.Text.Contains("```"), "chat markers");
        combo.SelectedIndex = (int)Target.Markdown;
        Require(body.Text == Source && !html.Visible, "existing Markdown preserved");
        combo.SelectedIndex = (int)Target.Original;
        Require(body.Text == Source, "original text");
        panel.Size = panel.MinimumSize;
        Application.DoEvents();
        Require(new[] { copy, cancel }.All(b => b.Visible && panel.ClientRectangle.Contains(panel.RectangleToClient(b.RectangleToScreen(b.ClientRectangle)))),
            "both actions fit at minimum size");
        cancel.PerformClick();
        Application.DoEvents();
        Require(!panel.Visible && panel.Staged == null && desktop.Writes == 0, "modeless cancellation without write");

        byte[] richBytes = Encoding.UTF8.GetBytes(Writer.ClipboardHtml("<h1>Rich 東京</h1><ul><li>First</li></ul>"));
        using var richPanel = new Preview(desktop, new(desktop.Current, "Unicode only", false, "Synthetic", IncomingHtml: richBytes),
            Target.Markdown, point);
        richPanel.Show();
        Application.DoEvents();
        Require(All(richPanel).OfType<TextBox>().Single().Text == "# Rich 東京\r\n\r\n- First" && desktop.Writes == 0,
            "Markdown preview uses the selected synthetic HTML");
        richPanel.CancelButton!.PerformClick();
        Application.DoEvents();

        const string guarded = "'001\t'=1+1";
        using var seen = new Preview(desktop, new(desktop.Current, guarded, false, "Synthetic"), Target.Excel, point,
            new StagedFormat(desktop.Current, Target.Excel));
        seen.Show();
        Application.DoEvents();
        Require(!((Button)seen.AcceptButton!).Enabled && All(seen).OfType<TextBox>().Single().Text == guarded,
            "reopening guarded fallback cannot add apostrophes");
        All(seen).OfType<ComboBox>().Single().SelectedIndex = (int)Target.Original;
        Require(((Button)seen.AcceptButton).Enabled, "explicitly choosing a different profile remains available");
        seen.CancelButton!.PerformClick();
        Application.DoEvents();

        string longSource = new string('x', 23999) + "e\u0301 with a tail";
        using var longPanel = new Preview(desktop, new(desktop.Current, longSource, true, "Synthetic"), Target.Original, point);
        longPanel.Show();
        Application.DoEvents();
        var longBody = All(longPanel).OfType<TextBox>().Single();
        Require(longBody.Text == new string('x', 23999) + "\r\n… preview truncated", "preview cutoff preserves graphemes");
        desktop.Current = new(2, 1);
        longPanel.AcceptButton!.PerformClick();
        Application.DoEvents();
        Require(longBody.TextLength == 0 && !((Button)longPanel.AcceptButton).Enabled && desktop.Writes == 0 && longPanel.Staged == null,
            "recopy clears stale text and prevents replacement");
        longPanel.CancelButton!.PerformClick();
        Application.DoEvents();
    }

    sealed class FakeTableModel : ITableModel
    {
        public int Calls;
        public TaskCompletionSource<string?> Result = new();
        public Task<string?> Classify(string rows, CancellationToken stopping)
        {
            Calls++;
            return Result.Task;
        }
    }

    static void AiPreview()
    {
        var desktop = new UiDesktop();
        var mock = new FakeTableModel();
        using var panel = new Preview(desktop,
            new(desktop.Current, "Name  ID\r\n東京  0007\r\nAda  0008", true, "Synthetic"),
            Target.Word, Screen.PrimaryScreen!.WorkingArea.Location, localModel: mock);
        panel.Show();
        Application.DoEvents();
        var button = All(panel).OfType<Button>().Single(b => b.Text.Contains("Local &AI"));
        var body = All(panel).OfType<TextBox>().Single();
        Require(button.Visible && button.Enabled && mock.Calls == 0, "AI appears for the eligible selection without querying");
        button.Focus();
        button.PerformClick();
        Application.DoEvents();
        Require(mock.Calls == 1 && desktop.Writes == 0 && ((Button)panel.AcceptButton!).Enabled, "explicit request leaves regular replacement available");
        mock.Result.SetResult("1");
        var status = All(panel).OfType<Label>().Single();
        Require(SpinWait.SpinUntil(() => { Application.DoEvents(); return status.Text.Contains("First row is a header"); }, 2000) &&
            body.Text.Contains("0007") && desktop.Writes == 0, "suggested preview never writes clipboard");
        mock.Result = new();
        button.Focus();
        button.PerformClick();
        desktop.Current = new(2, 1);
        mock.Result.SetResult("2");
        Require(SpinWait.SpinUntil(() => { Application.DoEvents(); return !((Button)panel.AcceptButton!).Enabled; }, 2000) &&
            body.TextLength == 0 && desktop.Writes == 0, "stale suggestion discards content without touching a fresh copy");
        panel.CancelButton!.PerformClick();
    }

    static bool ClipboardChecks(Desktop desktop, nint owner)
    {
        using var lab = new EmptyClipboardLab(desktop, owner);
        if (!lab.Seed(Source))
        {
            Console.WriteLine("SKIP Clipboard busy or nonempty. Use an isolated Windows session with a blank clipboard.");
            return false;
        }
        var clip = desktop.Read(true, lab.Last);
        Require(clip != null && clip.Simple && clip.Text == Source && clip.Stamp.Owner == owner, "read controlled Unicode");
        var rich = Writer.Make(Source, Target.Word);
        var mismatched = new Focus((nint)(-1), 1, "Synthetic");
        Require(desktop.Replace(new(clip!, rich, mismatched)).State == WriteState.Changed, "stale target refused");
        Require(desktop.Current == clip!.Stamp, "refusal preserves sequence");
        Require(desktop.Replace(new(clip, rich, CanCommit: () => false)).State == WriteState.Changed &&
            desktop.Current == clip.Stamp, "last-moment pause veto");
        Require(desktop.Replace(new(clip, rich, Deadline: new Deadline(() => 42, 41))).State == WriteState.Changed &&
            desktop.Current == clip.Stamp, "expired requests keep source");
        Require(lab.LockProbe(() => desktop.Read(expected: lab.Last) == null &&
            desktop.Replace(new(clip, rich)).State == WriteState.Unavailable), "contended clipboard is untouched");
        var applied = desktop.Replace(new(clip, rich));
        Require(lab.Track(applied), "Word transfer owned after close");
        Require(desktop.Read(true, lab.Last) == null, "rich source bypassed by seamless reader");
        Require(lab.VerifyFormats("HTML Format", Writer.ClipboardHtml(rich.Html!) + "\0"), "exact CF_HTML bytes, order and private marker");
        var richSource = desktop.ReadPreview(lab.Last);
        Require(richSource?.IncomingHtml != null && PreviewContext.Render(richSource, Target.Markdown, false, null)?.Text.StartsWith("# 東京") == true,
            "explicit preview converts owned CF_HTML to Markdown");
        Require(desktop.ReadPreview(clip.Stamp) == null, "rich read refuses a stale receipt");
        var staged = desktop.Read(expected: lab.Last);
        Require(staged != null && staged.Text == rich.Text, "Unicode fallback matches");
        var recovered = desktop.Replace(new(staged! with { GeneratedHtml = rich.Html }, new(Source, null, [])));
        Require(lab.Track(recovered) && desktop.Read(true, lab.Last)?.Text == Source, "conditional restoration");
        var original = desktop.Read(true, lab.Last)!;
        var cells = Writer.Make("0001\t-2.50\t=1+1\t東京 👩🏽‍💻\tA&B", Target.Excel);
        Require(desktop.Replace(new(original, cells with { Html = rich.Html })).State == WriteState.Unavailable &&
            desktop.Current == original.Stamp, "conflicting rich formats refused before clearing");
        Require(lab.Track(desktop.Replace(new(original, cells))), "guarded TSV transfer");
        Require(desktop.Read(true, lab.Last) == null, "typed clipboard bypassed by automatic reader");
        Require(lab.VerifyFormats("XML Spreadsheet", cells.SpreadsheetXml!), "exact UTF-8 spreadsheet data, order and marker");
        var sheet = desktop.Read(expected: lab.Last);
        Require(sheet?.Formats.Contains("XML Spreadsheet") == true &&
            sheet.Text == "'0001\t'-2.50\t'=1+1\t'東京 👩🏽‍💻\t'A&B", "guarded Unicode fallback with literal formula text");
        Require(desktop.Replace(new(original, rich)).State == WriteState.Changed, "newer data preserved");
        var restored = desktop.Replace(new(sheet! with { GeneratedSpreadsheetXml = cells.SpreadsheetXml }, new(Source, null, [])));
        Require(lab.Track(restored) && desktop.Read(true, lab.Last)?.Text == Source, "spreadsheet restored to source");
        Require(lab.Clean(), "only test-owned data cleared");
        return true;
    }
}

internal sealed class EmptyClipboardLab(Desktop desktop, nint owner) : IDisposable
{
    const string U = "user32.dll";
    const string K = "kernel32.dll";
    [DllImport(U)] static extern bool OpenClipboard(nint hwnd);
    [DllImport(U)] static extern bool CloseClipboard();
    [DllImport(U)] static extern bool EmptyClipboard();
    [DllImport(U, SetLastError = true)] static extern int CountClipboardFormats();
    [DllImport(U, SetLastError = true)] static extern uint EnumClipboardFormats(uint id);
    [DllImport(U)] static extern nint SetClipboardData(uint id, nint handle);
    [DllImport(U)] static extern nint GetClipboardData(uint id);
    [DllImport(U, CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
    [DllImport(K)] static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport(K)] static extern nint GlobalLock(nint handle);
    [DllImport(K)] static extern bool GlobalUnlock(nint handle);
    [DllImport(K)] static extern nint GlobalFree(nint handle);
    [DllImport(K)] static extern nuint GlobalSize(nint handle);
    readonly uint marker = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
    Stamp last;
    public Stamp Last => last;
    static bool Put(uint id, byte[] bytes)
    {
        nint h = GlobalAlloc(0x42, (nuint)bytes.Length);
        if (h == 0) return false;
        var ptr = GlobalLock(h);
        if (ptr == 0) { GlobalFree(h); return false; }
        try { Marshal.Copy(bytes, 0, ptr, bytes.Length); }
        finally { GlobalUnlock(h); }
        if (SetClipboardData(id, h) != 0) return true;
        GlobalFree(h);
        return false;
    }
    public bool Seed(string source)
    {
        if (marker == 0 || !OpenClipboard(owner)) return false;
        try
        {
            if (CountClipboardFormats() != 0 || Marshal.GetLastPInvokeError() != 0 ||
                EnumClipboardFormats(0) != 0 || Marshal.GetLastPInvokeError() != 0) return false;
            if (!EmptyClipboard()) return false;
            if (!Put(marker, new byte[4]) || !Put(13, Encoding.Unicode.GetBytes(source + "\0")))
            {
                EmptyClipboard();
                throw new InvalidOperationException("Could not seed synthetic data");
            }
        }
        finally { CloseClipboard(); }
        last = desktop.Current;
        return last.Valid && last.Owner == owner;
    }

    public bool Track(WriteResult result)
    {
        if (!result.Success || result.Stamp.Owner != owner) return false;
        last = result.Stamp;
        return last == desktop.Current;
    }

    public bool VerifyFormats(string format, string expected)
    {
        uint idRich = RegisterClipboardFormat(format);
        if (!OpenClipboard(0)) return false;
        try
        {
            if (desktop.Current != last) return false;
            var ids = new List<uint>();
            for (uint id = EnumClipboardFormats(0); id != 0 && ids.Count < 128; id = EnumClipboardFormats(id))
                ids.Add(id);
            if (Marshal.GetLastPInvokeError() != 0 || !ids.Contains(marker) || !ids.Contains(idRich) ||
                ids.IndexOf(marker) >= ids.IndexOf(idRich) || ids.IndexOf(idRich) >= ids.IndexOf(13)) return false;
            var bytes = Encoding.UTF8.GetBytes(expected);
            var handle = GetClipboardData(idRich);
            if (handle == 0 || GlobalSize(handle) < (nuint)bytes.Length) return false;
            var ptr = GlobalLock(handle);
            if (ptr == 0) return false;
            try
            {
                var actual = new byte[bytes.Length];
                Marshal.Copy(ptr, actual, 0, actual.Length);
                return actual.SequenceEqual(bytes);
            }
            finally { GlobalUnlock(handle); }
        }
        finally { CloseClipboard(); }
    }

    public bool LockProbe(Func<bool> action)
    {
        using var ready = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        bool held = false;
        var thread = new Thread(() =>
        {
            held = OpenClipboard(0);
            ready.Set();
            if (held)
            {
                try { release.Wait(TimeSpan.FromSeconds(5)); }
                finally { CloseClipboard(); }
            }
        });
        thread.Start();
        try { return ready.Wait(TimeSpan.FromSeconds(3)) && held && action(); }
        finally { release.Set(); thread.Join(); }
    }

    public bool Clean()
    {
        if (!last.Valid || last.Owner != owner || !OpenClipboard(owner)) return false;
        try
        {
            if (desktop.Current != last || !EmptyClipboard()) return false;
            last = default;
            return true;
        }
        finally { CloseClipboard(); }
    }

    public void Dispose() { if (last.Valid) Clean(); }
}
