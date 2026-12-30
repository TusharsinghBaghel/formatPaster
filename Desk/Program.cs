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

internal sealed class Tray : Control
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint hwnd, int id);
    const string ShortcutName = "Ctrl+Alt+Shift+V";
    readonly Desktop desktop;
    readonly Seamless seamless;
    readonly NotifyIcon icon = new() { Text = "PasteLens • " + ShortcutName };
    readonly ContextMenuStrip menu = new();
    readonly ToolStripMenuItem toggle = new("&Seamless Ctrl+V  •  this session");
    readonly bool registered;
    Preview? preview;
    StagedFormat? latest;
    bool opening, closing;
    public Tray()
    {
        Visible = false;
        desktop = new(Handle);
        seamless = new(Report);
        registered = RegisterHotKey(Handle, 1, 0x4007, 86);
        menu.Items.Add("&Preview clipboard" + (registered ? "    " + ShortcutName : ""), null, (_, _) => QueuePreview());
        toggle.Click += async (_, _) =>
        {
            if (closing || opening || preview != null) return;
            toggle.Enabled = false;
            bool enabled = !toggle.Checked;
            bool success = await seamless.SetEnabled(enabled);
            if (closing) return;
            if (!success) Notice("Could not change seamless mode. Preview is still available.");
            toggle.Checked = success && enabled;
            toggle.Enabled = preview == null && !opening;
            icon.Text = toggle.Checked ? "PasteLens • seamless on" : "PasteLens • preview";
        };
        menu.Items.Add(toggle);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("E&xit PasteLens", null, async (_, _) =>
        {
            if (closing) return;
            closing = true;
            preview?.Close();
            if (!await seamless.Stop())
                MessageBox.Show("Clipboard restoration could not be confirmed. Copy your source again before pasting.", "PasteLens", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Application.ExitThread();
        });
        try { icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch (Exception) { /* Fall back to a system icon if the shell is unavailable. */ }
        icon.Icon ??= SystemIcons.Application;
        icon.ContextMenuStrip = menu;
        icon.DoubleClick += (_, _) => QueuePreview();
        icon.Visible = true;
        if (!registered) Notice("Preview shortcut busy. Double-click the tray icon instead.");
        // Warm up bounded grammar paths with synthetic text only.
        const string sample = "# Hello **world**\n|A|B|\n|-|-|\n|1|2|";
        foreach (var mode in new[] { Target.Word, Target.Excel, Target.WhatsApp, Target.Plain })
            Automatic.Convert(sample, mode);
    }
    void Notice(string text) => icon.ShowBalloonTip(3500, "PasteLens", text, ToolTipIcon.Info);
    void Report(Warning warning)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try
        {
            BeginInvoke(() =>
            {
                if (!closing) Notice(warning == Warning.Recovered
                    ? "Paste preparation failed. The previous text was recovered."
                    : "Clipboard restoration could not be confirmed. Copy your source again.");
            });
        }
        catch (InvalidOperationException) { /* Exiting. */ }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312 && m.WParam == 1) ShowPreview();
        base.WndProc(ref m);
    }
    // Context menu clicks run before the native menu has completed dismissal.
    // Defer the foreground snapshot until the tray message returns.
    void QueuePreview()
    {
        if (!closing && IsHandleCreated) BeginInvoke(ShowPreview);
    }
    async void ShowPreview()
    {
        if (closing || opening) return;
        opening = true;
        toggle.Enabled = false;
        Preview? building = null;
        try
        {
            var stamp = desktop.Current;
            if (preview is { } existing)
            {
                if (stamp.Valid && existing.SourceStamp == stamp) { existing.Activate(); return; }
                // Supersede the old panel without resuming the hook in between.
                preview = null;
                existing.Close();
            }
            var initial = PreviewContext.Capture(desktop, Desktop.GetForegroundWindow());
            var anchor = Desktop.Anchor();
            if (await seamless.PauseForPreview(stamp) is not { } requested)
            {
                Notice("Clipboard changed or unavailable. Copy your selection again.");
                return;
            }
            if (closing || !initial.Matches(desktop, Desktop.GetForegroundWindow(), requested)) return;
            var clip = await Task.Run(() => desktop.Read(expected: requested)).WaitAsync(TimeSpan.FromSeconds(2));
            if (closing || !initial.Matches(desktop, Desktop.GetForegroundWindow(), requested)) return;
            if (clip == null || clip.Text.Length == 0)
            {
                Notice("Copy text first, or retry with a smaller selection.");
                return;
            }
            if (latest?.Stamp != clip.Stamp) latest = null;
            var panel = building = new Preview(desktop, clip, initial.Profile, anchor, latest);
            if (closing || !initial.Matches(desktop, Desktop.GetForegroundWindow(), clip.Stamp))
            {
                panel.Dispose();
                return;
            }
            preview = panel;
            panel.FormClosed += async (_, _) =>
            {
                if (!ReferenceEquals(preview, panel)) return;
                preview = null;
                if (closing || opening) return;
                if (panel.Staged.HasValue) latest = panel.Staged;
                await seamless.Resume(panel.Staged?.Stamp);
                if (!opening && preview == null && !closing) toggle.Enabled = true;
            };
            panel.Show();
        }
        catch (Exception)
        {
            preview = null;
            building?.Dispose();
            if (!closing) Notice("Preview unavailable. Copy a smaller selection or retry.");
        }
        finally
        {
            if (!closing && preview == null)
            {
                await seamless.Resume(null);
                if (!closing) toggle.Enabled = true;
            }
            opening = false;
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (registered && IsHandleCreated) UnregisterHotKey(Handle, 1);
            icon.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
