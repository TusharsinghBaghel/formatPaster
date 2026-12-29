using System.Runtime.InteropServices;
namespace PasteLens;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var instance = new Mutex(true, @"Local\PasteLens_1A9C", out bool first);
        if (!first) return;
        ApplicationConfiguration.Initialize();
        using var tray = new Tray();
        Application.Run();
    }
}
sealed class Tray : NativeWindow, IDisposable
{
    delegate nint Callback(int code, nint message, nint info);
    const string U = "user32.dll";
    [DllImport(U)] static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport(U)] static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport(U)] static extern nint SetWindowsHookExW(int type, Callback callback, nint module, uint thread);
    [DllImport(U)] static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport(U)] static extern nint CallNextHookEx(nint hook, int code, nint message, nint info);
    [DllImport(U)] static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll")] static extern nint GetModuleHandleW(nint name);
    readonly Desktop desktop;
    readonly Session session;
    readonly Callback callback;
    readonly NotifyIcon icon = new() { Icon = SystemIcons.Application, Text = "PasteLens • Ctrl+Alt+V" };
    readonly System.Windows.Forms.Timer clock = new() { Interval = 125 };
    nint hook;
    Preview? preview;
    bool preparing;
    public Tray()
    {
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
        desktop = new(Handle); session = new(desktop, () => Environment.TickCount64);
        callback = Observe;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Preview clipboard    Ctrl+Alt+V", null, (_, _) => ShowPreview());
        var toggle = new ToolStripMenuItem("Seamless Ctrl+V  •  this session");
        toggle.Click += (_, _) =>
        {
            if (hook == 0)
            {
                hook = SetWindowsHookExW(13, callback, GetModuleHandleW(0), 0);
                if (hook == 0) Notice("Seamless mode unavailable. Use Ctrl+Alt+V.");
            }
            else { UnhookWindowsHookEx(hook); hook = 0; session.Tick(true); }
            toggle.Checked = session.Enabled = hook != 0;
            icon.Text = session.Enabled ? "PasteLens • seamless on" : "PasteLens • Ctrl+Alt+V";
        };
        menu.Items.Add(toggle);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit PasteLens", null, (_, _) => Application.ExitThread());
        icon.ContextMenuStrip = menu; icon.DoubleClick += (_, _) => ShowPreview(); icon.Visible = true;
        clock.Tick += (_, _) => { try { session.Tick(); } catch { session.Enabled = false; } };
        clock.Start();
        bool registered = RegisterHotKey(Handle, 1, 0x4003, 86);
        Notice(registered ? "Ctrl+Alt+V previews a copy. Right-click the tray icon to enable seamless Ctrl+V." : "Shortcut busy. Double-click this icon for preview.");
        Writer.Make("# Hello\n|A|B|\n|-|-|\n|1|2|", Target.Word);
    }
    void Notice(string text) => icon.ShowBalloonTip(3500, "PasteLens", text, ToolTipIcon.Info);
    static bool Down(int key) => GetAsyncKeyState(key) < 0;
    nint Observe(int code, nint msg, nint info)
    {
        try
        {
            if (code == 0 && msg == 0x100 && !preparing && preview == null && Shortcut.Matches(Marshal.ReadInt32(info), Marshal.ReadInt32(info, 8), Down))
            {
                preparing = true;
                try { if (desktop.Version != desktop.Staged) session.Prepare(); } finally { preparing = false; }
            }
        }
        catch {/* Never suppress native input. */}
        return CallNextHookEx(0, code, msg, info);
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312) ShowPreview();
        base.WndProc(ref m);
    }
    void ShowPreview()
    {
        if (preview != null) { preview.Activate(); return; }
        if (session.Busy) session.Tick(true);
        if (session.Busy) { Notice("Clipboard busy. Try again."); return; }
        try
        {
            var target = Session.Detect(desktop.Active().Name) ?? Target.Plain;
            var clip = desktop.Read();
            if (clip == null || clip.Text.Length == 0) { Notice("Copy some text first, or retry if another app is using the clipboard."); return; }
            preview = new Preview(desktop, clip, target);
            preview.FormClosed += (_, _) => preview = null;
            preview.Show(); preview.Activate();
        }
        catch { preview = null; Notice("Preview unavailable. Try copying a smaller selection."); }
    }
    public void Dispose()
    {
        clock.Dispose();
        if (hook != 0) UnhookWindowsHookEx(hook);
        UnregisterHotKey(Handle, 1);
        try { session.Tick(true); } catch { }
        icon.Dispose(); DestroyHandle();
    }
}
