using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
namespace PasteLens;

sealed class Desktop(nint owner) : IDesktop
{
    const string U = "user32.dll", K = "kernel32.dll";
    [DllImport(U)] internal static extern nint GetForegroundWindow();
    [DllImport(U)] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport(U)] static extern bool OpenClipboard(nint hwnd);
    [DllImport(U)] static extern bool CloseClipboard();
    [DllImport(U)] static extern bool EmptyClipboard();
    [DllImport(U)] static extern uint GetClipboardSequenceNumber();
    [DllImport(U)] static extern nint GetClipboardData(uint id);
    [DllImport(U)] static extern nint SetClipboardData(uint id, nint handle);
    [DllImport(U)] static extern uint EnumClipboardFormats(uint id);
    [DllImport(U)] static extern int CountClipboardFormats();
    [DllImport(U, CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
    [DllImport(K)] static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport(K)] static extern nint GlobalFree(nint handle);
    [DllImport(K)] static extern nint GlobalLock(nint handle);
    [DllImport(K)] static extern bool GlobalUnlock(nint handle);
    [DllImport(K)] static extern nuint GlobalSize(nint handle);
    public uint Staged { get; set; }
    readonly uint privateFormat = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
    readonly uint html = RegisterClipboardFormat("HTML Format");
    readonly uint rtf = RegisterClipboardFormat("Rich Text Format");
    public uint Version => GetClipboardSequenceNumber();
    public Focus Active()
    {
        var window = GetForegroundWindow();
        GetWindowThreadProcessId(window, out uint pid);
        using var process = Process.GetProcessById((int)pid);
        return new(window, pid, process.ProcessName);
    }
    static string? Unicode()
    {
        var h = GetClipboardData(13);
        if (h == 0) return null;
        var size = GlobalSize(h);
        if (size is < 2 or > 410000) return null;
        var ptr = GlobalLock(h);
        if (ptr == 0) return null;
        try
        {
            string value = Marshal.PtrToStringUni(ptr, (int)size / 2);
            int end = value.IndexOf('\0');
            return end is < 0 or > 200000 ? null : value[..end];
        }
        finally { GlobalUnlock(h); }
    }
    public Clip? Read()
    {
        if (!OpenClipboard(owner)) return null;
        try
        {
            var ids = new HashSet<uint>();
            for (uint id = EnumClipboardFormats(0); id != 0; id = EnumClipboardFormats(id))
                if (!ids.Add(id) || ids.Count > 128) return null;
            if (!ids.Contains(13) || ids.Count != CountClipboardFormats()) return null;
            var value = Unicode();
            if (value == null) return null;
            bool simple = ids.All(x => x is 1 or 7 or 13 or 16 || x == privateFormat);
            return new(Version, value, simple, "Unicode" + (ids.Contains(html) ? " + HTML" : "") + (ids.Contains(rtf) ? " + RTF" : "") + (simple ? "" : " • multiple formats"));
        }
        finally { CloseClipboard(); }
    }
    static nint Allocate(byte[] data)
    {
        nint h = GlobalAlloc(2, (nuint)data.Length);
        if (h == 0) return 0;
        var ptr = GlobalLock(h);
        if (ptr == 0) { GlobalFree(h); return 0; }
        try { Marshal.Copy(data, 0, ptr, data.Length); }
        finally { GlobalUnlock(h); }
        return h;
    }
    static bool Put(uint id, ref nint h)
    {
        if (SetClipboardData(id, h) == 0) return false;
        h = 0; return true;
    }
    public uint Replace(uint expected, Payload data, Focus? target)
    {
        nint text = 0, rich = 0, rollback = 0, privacy = 0;
        bool opened = false;
        try
        {
            privacy = Allocate(new byte[4]);
            if (privacy == 0 || privateFormat == 0) return 0;
            text = Allocate(Encoding.Unicode.GetBytes(data.Text + "\0"));
            if (data.Html != null)
            {
                rich = Allocate(Encoding.UTF8.GetBytes(Writer.ClipboardHtml(data.Html) + "\0"));
                if (rich == 0 || html == 0) return 0;
            }
            if (text == 0 || expected == 0 || !(opened = OpenClipboard(owner)) || Version != expected) return 0;
            var prior = Unicode();
            if (prior == null) return 0;
            rollback = Allocate(Encoding.Unicode.GetBytes(prior + "\0"));
            if (rollback == 0 || Version != expected || target != null && Active() != target || !EmptyClipboard()) return 0;
            if (!Put(privateFormat, ref privacy) || !Put(13, ref text) || rich != 0 && !Put(html, ref rich))
            {
                // Keep the exclusion flag in place on a partial write.
                Put(13, ref rollback); return 0;
            }
            return Version;
        }
        finally
        {
            if (opened) CloseClipboard();
            if (privacy != 0) GlobalFree(privacy);
            if (text != 0) GlobalFree(text);
            if (rich != 0) GlobalFree(rich);
            if (rollback != 0) GlobalFree(rollback);
        }
    }
}
