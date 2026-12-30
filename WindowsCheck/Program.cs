using PasteLens;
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
        if (args.Length != 1 || args[0] is not ("--ui" or "--clipboard"))
        {
            Console.WriteLine("Run --ui for a synthetic preview, or --clipboard for a native test on an empty disposable clipboard.");
            return 2;
        }
        try
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using var owner = new Control { Visible = false };
            var desktop = new Desktop(owner.Handle);
            if (args[0] == "--ui") Ui(desktop);
            else if (!ClipboardChecks(desktop, owner.Handle)) return 3;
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

    static void Ui(Desktop desktop)
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        using var panel = new Preview(desktop, new(default, Source, true, "Synthetic"), Target.Word, new Point(area.Right - 1, area.Bottom - 1));
        panel.Show();
        Application.DoEvents();
        var controls = All(panel).ToList();
        var combo = controls.OfType<ComboBox>().Single();
        var body = controls.OfType<TextBox>().Single();
        Require(panel.Visible && !panel.ShowInTaskbar && !panel.MaximizeBox, "compact modeless preview");
        Require(area.Contains(panel.Bounds), "preview fits primary work area");
        Require(combo.AccessibleName == "Destination" && body.ReadOnly && body.AccessibleName != null, "named keyboard controls");
        Require(combo.SelectedIndex == (int)Target.Word && body.Text.StartsWith("東京 🚀"), "Word plain fallback");
        var html = controls.OfType<CheckBox>().Single(c => c.Text.Contains("HTML"));
        html.Checked = true;
        Require(body.Text.Contains("<h1 ") && body.Text.Contains("<table "), "generated HTML source");
        combo.SelectedIndex = (int)Target.Excel;
        Require(!html.Enabled && body.Text.Contains("'0001\t'=1+1"), "guarded cells");
        combo.SelectedIndex = (int)Target.WhatsApp;
        Require(body.Text.StartsWith("*東京 🚀*") && body.Text.Contains("```"), "chat markers");
        combo.SelectedIndex = (int)Target.Original;
        Require(body.Text == Source, "original text");
        Require(panel.CancelButton != null && panel.AcceptButton != null, "cancel and accept buttons registered");
        panel.CancelButton!.PerformClick();
        Application.DoEvents();
        Require(!panel.Visible && panel.Staged == null, "modeless cancellation without write");
    }

    static bool ClipboardChecks(Desktop desktop, nint owner)
    {
        using var lab = new EmptyClipboardLab(desktop, owner);
        if (!lab.Seed(Source))
        {
            Console.WriteLine("SKIP Clipboard busy or nonempty. Use an isolated Windows session with a blank clipboard.");
            return false;
        }
        var clip = desktop.Read(true);
        Require(clip != null && clip.Simple && clip.Text == Source && clip.Stamp.Owner == owner, "read controlled Unicode");
        var rich = Writer.Make(Source, Target.Word);
        var mismatched = new Focus((nint)(-1), 1, "Synthetic");
        Require(desktop.Replace(new(clip!, rich, mismatched)).State == WriteState.Changed, "stale target refused");
        Require(desktop.Current == clip!.Stamp, "refusal preserves sequence");
        Require(lab.LockProbe(() => desktop.Read() == null &&
            desktop.Replace(new(clip, rich)).State == WriteState.Unavailable), "contended clipboard is untouched");
        var applied = desktop.Replace(new(clip, rich));
        Require(lab.Track(applied), "Word transfer owned after close");
        Require(desktop.Read(true) == null, "rich source bypassed by seamless reader");
        Require(lab.VerifyFormats("HTML Format", Writer.ClipboardHtml(rich.Html!) + "\0"), "exact CF_HTML bytes, order and private marker");
        var staged = desktop.Read();
        Require(staged != null && staged.Text == rich.Text, "Unicode fallback matches");
        var recovered = desktop.Replace(new(staged! with { GeneratedHtml = rich.Html }, new(Source, null, [])));
        Require(lab.Track(recovered) && desktop.Read(true)?.Text == Source, "conditional restoration");
        var original = desktop.Read(true)!;
        var cells = Writer.Make("0001\t-2.50\t=1+1\t東京 👩🏽‍💻\tA&B", Target.Excel);
        Require(desktop.Replace(new(original, cells with { Html = rich.Html })).State == WriteState.Unavailable &&
            desktop.Current == original.Stamp, "conflicting rich formats refused before clearing");
        Require(lab.Track(desktop.Replace(new(original, cells))), "guarded TSV transfer");
        Require(desktop.Read(true) == null, "typed clipboard bypassed by automatic reader");
        Require(lab.VerifyFormats("XML Spreadsheet", cells.SpreadsheetXml!), "exact UTF-8 spreadsheet data, order and marker");
        var sheet = desktop.Read();
        Require(sheet?.Formats.Contains("XML Spreadsheet") == true &&
            sheet.Text == "'0001\t'-2.50\t'=1+1\t'東京 👩🏽‍💻\t'A&B", "guarded Unicode fallback with literal formula text");
        Require(desktop.Replace(new(original, rich)).State == WriteState.Changed, "newer data preserved");
        var restored = desktop.Replace(new(sheet! with { GeneratedSpreadsheetXml = cells.SpreadsheetXml }, new(Source, null, [])));
        Require(lab.Track(restored) && desktop.Read(true)?.Text == Source, "spreadsheet restored to source");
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
