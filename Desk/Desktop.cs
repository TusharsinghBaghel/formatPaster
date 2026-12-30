using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PasteLens;

// Clipboard IO is isolated here. Read is also used by a time-limited worker. Only the owning
// message thread can call Replace, with an owned message window and a fully prepared transaction.
internal sealed class Desktop(nint owner) : IDesktop
{
    const string U = "user32.dll", K = "kernel32.dll";
    const uint UnicodeText = 13;
    [DllImport(U)] internal static extern nint GetForegroundWindow();
    [DllImport(U)] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport(U)] static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
    [DllImport(U, CharSet = CharSet.Unicode)] static extern int GetClassName(nint hwnd, StringBuilder name, int capacity);
    [DllImport(U, SetLastError = true, ExactSpelling = true)] static extern nint GetWindowLongPtrW(nint hwnd, int index);
    [DllImport(U)] static extern bool ClientToScreen(nint hwnd, ref Point point);
    [DllImport(U)] static extern bool OpenClipboard(nint hwnd);
    [DllImport(U)] static extern bool CloseClipboard();
    [DllImport(U)] static extern bool EmptyClipboard();
    [DllImport(U)] static extern nint GetClipboardOwner();
    [DllImport(U)] static extern uint GetClipboardSequenceNumber();
    [DllImport(U)] static extern nint GetClipboardData(uint id);
    [DllImport(U)] static extern nint SetClipboardData(uint id, nint handle);
    [DllImport(U, SetLastError = true)] static extern uint EnumClipboardFormats(uint id);
    [DllImport(U, CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
    [DllImport(K)] static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport(K)] static extern nint GlobalFree(nint handle);
    [DllImport(K)] static extern nint GlobalLock(nint handle);
    [DllImport(K)] static extern bool GlobalUnlock(nint handle);
    [DllImport(K)] static extern nuint GlobalSize(nint handle);

    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo
    {
        public int Size, Flags;
        public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int Left, Top, Right, Bottom;
    }

    readonly uint privateFormat = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
    readonly uint html = RegisterClipboardFormat("HTML Format");
    readonly uint spreadsheet = RegisterClipboardFormat("XML Spreadsheet");
    readonly uint rtf = RegisterClipboardFormat("Rich Text Format");
    public Stamp Current
    {
        get
        {
            var before = GetClipboardSequenceNumber();
            var window = GetClipboardOwner();
            return GetClipboardSequenceNumber() == before ? new(before, window) : default;
        }
    }
    static string? WindowClass(nint window)
    {
        var name = new StringBuilder(260);
        return GetClassName(window, name, name.Capacity) > 0 ? name.ToString() : null;
    }

    internal static bool AllowedSurface(nint window, nint field, int guiFlags)
    {
        const int styleIndex = -16; // GWL_STYLE
        var style = GetWindowLongPtrW(field, styleIndex);
        if (style == 0 && Marshal.GetLastPInvokeError() != 0) return false;
        return FocusPolicy.Allowed(WindowClass(window), WindowClass(field), guiFlags, style.ToInt64());
    }

    public Focus Active()
    {
        var window = GetForegroundWindow();
        if (window == 0) return default;
        uint thread = GetWindowThreadProcessId(window, out uint pid);
        var info = new GuiInfo { Size = Marshal.SizeOf<GuiInfo>() };
        if (thread == 0 || pid == 0 || !GetGUIThreadInfo(thread, ref info) ||
            info.Focus == 0 || info.Active != window || info.MenuOwner != 0 || info.MoveSize != 0) return default;
        if (GetWindowThreadProcessId(info.Focus, out uint focusedPid) == 0 || focusedPid != pid) return default;
        using var process = Process.GetProcessById((int)pid);
        string name = process.ProcessName;
        if (Session.Detect(name).HasValue && !AllowedSurface(window, info.Focus, info.Flags)) return default;
        return new(window, pid, name, info.Focus);
    }

    public static Point Anchor()
    {
        var info = new GuiInfo { Size = Marshal.SizeOf<GuiInfo>() };
        if (GetGUIThreadInfo(0, ref info) && info.Caret != 0)
        {
            Point caret = new(info.Left, info.Bottom);
            if (ClientToScreen(info.Caret, ref caret)) return caret;
        }
        return Cursor.Position;
    }

    static string? Unicode(int maxUnits)
    {
        var h = GetClipboardData(UnicodeText);
        if (h == 0) return null;
        var size = GlobalSize(h);
        // HGLOBAL can include allocator padding. Never scan an unbounded or unterminated block.
        if (size < 2 || size > (nuint)(maxUnits * 2 + 8192)) return null;
        var ptr = GlobalLock(h);
        if (ptr == 0) return null;
        try
        {
            string value = Marshal.PtrToStringUni(ptr, Math.Min((int)size / 2, maxUnits + 1));
            int end = value.IndexOf('\0');
            return end < 0 ? null : value[..end];
        }
        finally { GlobalUnlock(h); }
    }

    public Clip? Read(bool simpleOnly = false, Stamp? expected = null) =>
        ReadCore(simpleOnly, expected, false);

    // Only the explicit preview can request a rich source. It holds the same
    // clipboard lock and checks the same receipt around both representations.
    internal Clip? ReadPreview(Stamp expected) => ReadCore(false, expected, true);

    static byte[]? ReadHtml(uint format)
    {
        var handle = GetClipboardData(format);
        if (handle == 0) return null;
        nuint size = GlobalSize(handle);
        if (size == 0 || size > MarkdownSource.MaxHtmlBytes) return null;
        var pointer = GlobalLock(handle);
        if (pointer == 0) return null;
        try
        {
            var bytes = new byte[(int)size];
            Marshal.Copy(pointer, bytes, 0, bytes.Length);
            return bytes;
        }
        finally { GlobalUnlock(handle); }
    }

    Clip? ReadCore(bool simpleOnly, Stamp? expected, bool readRich)
    {
        // Opening with NULL is read-only here. No format is requested until the metadata check.
        if (!OpenClipboard(0)) return null;
        try
        {
            var stamp = Current;
            if (expected.HasValue && stamp != expected) return null;
            var ids = new HashSet<uint>();
            for (uint id = EnumClipboardFormats(0); id != 0; id = EnumClipboardFormats(id))
                if (!ids.Add(id) || ids.Count > 128) return null;
            if (Marshal.GetLastPInvokeError() != 0 || !ids.Contains(UnicodeText) || !stamp.Valid) return null;
            // Respect exclusion markers from password managers and other applications.
            bool simple = ids.All(x => x is 1 or 7 or UnicodeText or 16 || x == privateFormat && stamp.Owner == owner);
            if (simpleOnly && !simple) return null;
            var value = Unicode(simpleOnly ? 12000 : 200000);
            if (value == null || stamp != Current) return null;
            var incoming = readRich && ids.Contains(html) ? ReadHtml(html) : null;
            if (stamp != Current) return null;
            return new(stamp, value, simple, "Unicode" + (ids.Contains(html) ? " + HTML" : "") +
                (ids.Contains(rtf) ? " + RTF" : "") + (ids.Contains(spreadsheet) ? " + XML Spreadsheet" : "") + (simple ? "" : " • multiple formats"), IncomingHtml: incoming);
        }
        finally { CloseClipboard(); }
    }

    // No allocation, rendering or focus query is performed after the irreversible clear.
    sealed class Batch(uint exclude, uint htmlId, uint spreadsheetId) : ITransfer, IDisposable
    {
        readonly nint[,] handles = new nint[2, (int)Part.Text + 1];
        static nint Allocate(byte[] bytes)
        {
            nint h = GlobalAlloc(0x0042, (nuint)bytes.Length); // movable, zero-initialized
            if (h == 0) return 0;
            var ptr = GlobalLock(h);
            if (ptr == 0) { GlobalFree(h); return 0; }
            try { Marshal.Copy(bytes, 0, ptr, bytes.Length); }
            finally { GlobalUnlock(h); }
            return h;
        }
        public bool Prepare(int slot, string text, string? html, string? xml, out Part? rich)
        {
            rich = html != null ? Part.Html : xml != null ? Part.Spreadsheet : null;
            if (exclude == 0 || html != null && (htmlId == 0 || xml != null) || xml != null && spreadsheetId == 0)
                return false;
            handles[slot, (int)Part.Private] = Allocate(new byte[4]);
            handles[slot, (int)Part.Text] = Allocate(Encoding.Unicode.GetBytes(text + "\0"));
            if (html != null) handles[slot, (int)Part.Html] = Allocate(Encoding.UTF8.GetBytes(Writer.ClipboardHtml(html) + "\0"));
            if (xml != null) handles[slot, (int)Part.Spreadsheet] = Allocate(Encoding.UTF8.GetBytes(xml));
            return handles[slot, (int)Part.Private] != 0 && handles[slot, (int)Part.Text] != 0 &&
                (!rich.HasValue || handles[slot, (int)rich.Value] != 0);
        }
        public bool Clear(bool rollback) => EmptyClipboard();
        public bool Send(Part part, bool rollback)
        {
            uint id = part switch { Part.Private => exclude, Part.Html => htmlId, Part.Spreadsheet => spreadsheetId, Part.Text => UnicodeText, _ => 0 };
            ref var h = ref handles[rollback ? 1 : 0, (int)part];
            if (h == 0 || SetClipboardData(id, h) == 0) return false;
            h = 0; // The OS owns the handle now.
            return true;
        }
        public void Dispose()
        {
            foreach (var h in handles) if (h != 0) GlobalFree(h);
        }
    }

    public WriteResult Replace(Change change)
    {
        var expected = change.Before;
        if (owner == 0 || !expected.Stamp.Valid || expected.Stamp != Current || change.Deadline?.Expired == true)
            return new(WriteState.Changed);
        using var batch = new Batch(privateFormat, html, spreadsheet);
        if (!batch.Prepare(0, change.After.Text, change.After.Html, change.After.SpreadsheetXml, out var rich) ||
            !batch.Prepare(1, expected.Text, expected.GeneratedHtml, expected.GeneratedSpreadsheetXml, out var previousRich)) return new(WriteState.Unavailable);
        if (!OpenClipboard(owner)) return new(WriteState.Unavailable);
        WriteState state;
        try
        {
            if (expected.Stamp != Current) return new(WriteState.Changed);
            string? currentText = Unicode(expected.Text.Length);
            if (currentText == null) return new(WriteState.Unavailable);
            if (currentText != expected.Text ||
                change.Target is { } target && Active() != target || expected.Stamp != Current ||
                change.Deadline?.Expired == true || change.CanCommit?.Invoke() == false) return new(WriteState.Changed);
            state = Transfer.Commit(batch, rich, previousRich);
        }
        finally { CloseClipboard(); }
        if (state == WriteState.Unavailable) return new(state);
        // Windows can synthesize text formats while closing. Sample the receipt after close
        // and only accept the stamp if this message window still owns the clipboard.
        var receipt = Current;
        if (!receipt.Valid) return new(WriteState.Failed);
        if (state == WriteState.Failed) return new(state, receipt.Owner == owner ? receipt : default);
        return receipt.Owner == owner ? new(state, receipt) : new(WriteState.Changed);
    }
}
