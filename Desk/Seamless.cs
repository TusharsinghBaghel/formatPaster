using System.Runtime.InteropServices;
namespace PasteLens;

// A dedicated message loop prevents painting, menus and preview work from blocking keyboard
// delivery. Commands affecting the lease and hook run on this thread in FIFO order.
internal sealed class Seamless(Action<Warning> warning)
{
    readonly TaskCompletionSource<Control> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    volatile bool paused = true;
    nint hook;
    Session? session;
    PasteFlow? flow;
    Callback? callback;
    Stamp? staged;
    long lastWarn;

    delegate nint Callback(int code, nint message, nint info);
    [DllImport("user32.dll")] static extern nint SetWindowsHookExW(int type, Callback callback, nint module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] static extern nint CallNextHookEx(nint hook, int code, nint message, nint info);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll")] static extern nint GetModuleHandleW(nint name);

    Thread? background;
    public void Start()
    {
        if (background != null) return;
        background = new Thread(Pump) { IsBackground = true, Name = "PasteLens shortcuts" };
        background.SetApartmentState(ApartmentState.STA);
        background.Start();
    }

    void Pump()
    {
        try
        {
            using var dispatch = new Control { Visible = false };
            var desktop = new Desktop(dispatch.Handle);
            session = new(desktop, () => Environment.TickCount64, new ReadBudget(), () => !paused);
            flow = new PasteFlow(session, static message => CallNextHookEx(0, message.Code, message.Message, message.Info));
            callback = Observe;
            using var timer = new System.Windows.Forms.Timer { Interval = 125 };
            timer.Tick += (_, _) =>
            {
                session.Tick(!session.Enabled);
                var note = session.TakeNotice();
                if (note != Warning.None && (lastWarn == 0 || Environment.TickCount64 - lastWarn > 5000))
                {
                    lastWarn = Environment.TickCount64;
                    warning(note);
                }
            };
            timer.Start();
            ready.TrySetResult(dispatch);
            Application.Run();
        }
        catch (Exception e) { ready.TrySetException(e); }
        finally
        {
            paused = true;
            Uninstall();
            session?.Tick(true);
        }
    }

    static bool Down(int key) => GetAsyncKeyState(key) < 0;
    nint Observe(int code, nint message, nint info)
    {
        bool physicalPaste = false;
        try
        {
            physicalPaste = !paused && code == 0 && message == 0x100 &&
                Shortcut.Matches(Marshal.ReadInt32(info), Marshal.ReadInt32(info, 8), Down);
        }
        catch (Exception) { /* Forward unchanged even on metadata failure. */ }
        return flow!.Relay(new(code, message, info), physicalPaste, staged);
    }

    void Uninstall()
    {
        if (session != null) session.Enabled = false;
        if (hook != 0 && UnhookWindowsHookEx(hook)) hook = 0;
    }

    async Task<bool> Dispatch(Func<bool> operation)
    {
        if (background == null) return false;
        try
        {
            var control = await ready.Task.WaitAsync(TimeSpan.FromSeconds(2));
            if (control.IsDisposed) return false;
            return await control.InvokeAsync(operation);
        }
        catch (Exception) { paused = true; return false; }
    }

    public Task<bool> SetEnabled(bool enabled)
    {
        paused = true;
        if (enabled) Start();
        return Dispatch(() =>
        {
            if (enabled)
            {
                if (hook == 0) hook = SetWindowsHookExW(13, callback!, GetModuleHandleW(0), 0);
                session!.Enabled = hook != 0;
                paused = !session.Enabled;
                return session.Enabled;
            }
            Uninstall();
            session!.Tick(true);
            return true;
        });
    }

    public async Task<Stamp?> PauseForPreview(Stamp requested)
    {
        paused = true;
        if (!requested.Valid) return null;
        if (background == null) return requested;
        Stamp? approved = null;
        bool ok = await Dispatch(() =>
        {
            approved = session!.ForPreview(requested);
            return approved.HasValue;
        });
        return ok ? approved : null;
    }

    public Task<bool> Resume(Stamp? manual)
    {
        if (background == null) return Task.FromResult(true);
        return Dispatch(() =>
        {
            if (manual.HasValue) staged = manual;
            paused = !session!.Enabled;
            return true;
        });
    }

    public async Task<bool> Stop()
    {
        paused = true;
        if (background == null) return true;
        bool restored = await Dispatch(() =>
        {
            Uninstall();
            session!.Tick(true);
            return session.Settled;
        });
        for (int retry = 0; !restored && retry < 8; retry++)
        {
            await Task.Delay(125);
            restored = await Dispatch(() => { session!.Tick(true); return session.Settled; });
        }
        await Dispatch(() => { Application.ExitThread(); return true; });
        return restored;
    }
}
