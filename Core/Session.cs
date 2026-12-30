namespace PasteLens;

public readonly record struct Focus(nint Window, uint Process, string Name, nint Control = 0);
public readonly record struct Stamp(uint Version, nint Owner)
{
    public bool Valid => Version != 0;
}

public sealed record Clip(Stamp Stamp, string Text, bool Simple, string Formats, string? GeneratedHtml = null, string? GeneratedSpreadsheetXml = null, byte[]? IncomingHtml = null);
public readonly record struct Deadline(Func<long> Clock, long Until)
{
    public int Remaining => (int)Math.Clamp(Until - Clock(), 0, int.MaxValue);
    public bool Expired => Remaining == 0;
}
public sealed record Change(Clip Before, Payload After, Focus? Target = null, Deadline? Deadline = null, Func<bool>? CanCommit = null);
public enum WriteState { Unavailable, Changed, Applied, RolledBack, Failed }
public readonly record struct WriteResult(WriteState State, Stamp Stamp = default)
{
    public bool Success => State == WriteState.Applied && Stamp.Valid;
}

public interface IDesktop
{
    Focus Active();
    Clip? Read(bool simpleOnly = false, Stamp? expected = null);
    // Recheck stamp, expected content, focus and deadline with the clipboard open.
    WriteResult Replace(Change change);
    Stamp Current { get; }
}

public enum Warning { None, RestoreExpired, WriteFailed, Recovered }

public enum ReadExit { NoResult, Returned, Busy, Timeout }

// An abandoned job may finish reading or converting, but it never receives a write method.
public sealed class ReadBudget
{
    int occupied;
    public bool IsBusy => Volatile.Read(ref occupied) != 0;
    // The single calling thread can inspect this result immediately. Late worker
    // completion never updates it. No input, destination or timing history is kept.
    public ReadExit LastExit { get; private set; }
    public T? Run<T>(Func<T?> job, Deadline limit) where T : class
    {
        LastExit = ReadExit.Timeout;
        if (limit.Expired) return null;
        if (Interlocked.CompareExchange(ref occupied, 1, 0) != 0)
        {
            LastExit = ReadExit.Busy;
            return null;
        }
        var task = Task.Run(() =>
        {
            try { return limit.Expired ? null : job(); }
            catch (Exception) { return null; }
            finally { Volatile.Write(ref occupied, 0); }
        });
        if (!task.Wait(limit.Remaining) || limit.Expired) return null;
        LastExit = task.Result == null ? ReadExit.NoResult : ReadExit.Returned;
        return task.Result;
    }
}

// Single writer. Only the read/convert stage can run on a worker.
// Keep a source only until the corresponding temporary clipboard is restored, replaced or expired.
public sealed class Session(IDesktop desktop, Func<long> now, ReadBudget? worker = null, Func<bool>? permitted = null)
{
    sealed record Lease(string Original, Clip Temporary, Focus Destination, long Due, long Expiry);
    Lease? pending;
    // Remember only an identity after recovery failed. Reprocessing generated TSV can
    // add a second apostrophe. A new user copy always gets a new stamp.
    Stamp? abandoned;
    bool processing;
    const int RestoreAfter = 1350, RetryWindow = 10000;
    public const int MaxPrepareMs = 35;
    public static Target? Detect(string? name) => name?.ToLowerInvariant() switch
    {
        "winword" => Target.Word,
        "excel" => Target.Excel,
        "notepad" => Target.Plain,
        "whatsapp" => Target.WhatsApp,
        _ => null
    };
    public bool Busy => pending != null;
    public bool Settled
    {
        get
        {
            if (processing || Busy) return false;
            if (abandoned is not { } suspect) return true;
            var current = desktop.Current;
            return current.Valid && current != suspect;
        }
    }
    public bool Enabled { get; set; }
    bool Allowed() => Enabled && permitted?.Invoke() != false;
    public Warning Notice { get; private set; }
    public Warning TakeNotice()
    {
        var value = Notice;
        Notice = Warning.None;
        return value;
    }

    public void Tick(bool force = false)
    {
        if (processing) return;
        processing = true;
        try { Restore(force); }
        catch (Exception) { ExpireIfNecessary(); }
        finally { processing = false; }
    }
    void ExpireIfNecessary()
    {
        if (pending != null && now() >= pending.Expiry)
        {
            abandoned = pending.Temporary.Stamp;
            pending = null;
            Notice = Warning.RestoreExpired;
        }
    }
    void Abandon(Stamp fallback, Stamp receipt, Warning warning)
    {
        // Recovery may have changed the clipboard sequence even on error.
        // Retain only that identity, never an unbounded copy of the original.
        abandoned = receipt.Valid ? receipt : fallback;
        pending = null;
        Notice = warning;
    }

    Stamp? Restore(bool force)
    {
        if (pending is not { } p) return null;
        var current = desktop.Current;
        if (current.Valid && current != p.Temporary.Stamp) { pending = null; return null; }
        ExpireIfNecessary();
        if (!current.Valid || pending == null || (!force && now() < p.Due)) return null;
        var result = desktop.Replace(new(p.Temporary, new(p.Original, null, [])));
        switch (result.State)
        {
            case WriteState.Applied when result.Success && result.Stamp.Owner == p.Temporary.Stamp.Owner:
                pending = null;
                return result.Stamp;
            case WriteState.Changed:
                pending = null;
                break;
            case WriteState.Applied:
            case WriteState.Failed:
                Abandon(p.Temporary.Stamp, result.Stamp, Warning.WriteFailed);
                break;
            case WriteState.RolledBack:
                if (result.Stamp.Valid && result.Stamp.Owner == p.Temporary.Stamp.Owner)
                    pending = p with { Temporary = p.Temporary with { Stamp = result.Stamp } };
                else Abandon(p.Temporary.Stamp, result.Stamp, Warning.RestoreExpired);
                break;
        }
        return null;
    }
    // Preview may replace a temporary output with the source. Never use a
    // different copy made while the request was waiting for the hook thread.
    public Stamp? ForPreview(Stamp requested)
    {
        if (processing || !requested.Valid || requested == abandoned || desktop.Current != requested) return null;
        if (pending?.Temporary.Stamp != requested)
        {
            pending = null;
            return requested;
        }
        processing = true;
        try
        {
            var receipt = Restore(true);
            return receipt.HasValue && desktop.Current == receipt.Value ? receipt : null;
        }
        catch (Exception) { ExpireIfNecessary(); return null; }
        finally { processing = false; }
    }

    public bool Prepare(Stamp? staged = null)
    {
        if (processing || !Allowed()) return false;
        processing = true;
        try { return OnPaste(staged); }
        catch (Exception) { return false; }
        finally { processing = false; }
    }
    bool OnPaste(Stamp? staged)
    {
        var deadline = new Deadline(now, now() + MaxPrepareMs);
        var stamp = desktop.Current;
        if (!stamp.Valid || stamp == staged || stamp == abandoned) return false;
        Focus focus;
        try { focus = desktop.Active(); }
        catch (Exception)
        {
            Restore(true);
            return false;
        }
        if (pending is { } p)
        {
            if (stamp == p.Temporary.Stamp && p.Destination == focus && now() < p.Expiry)
            {
                // A second press can consume the same payload. Do not churn the clipboard.
                pending = p with { Due = now() + RestoreAfter, Expiry = now() + RetryWindow };
                return false;
            }
            if (stamp != p.Temporary.Stamp) pending = null;
            else
            {
                // Even a recopy by the same owner invalidates this paste. Only
                // the precise receipt for a successful restore can be reused.
                if (Restore(true) is not { } restored || desktop.Current != restored) return false;
                stamp = restored;
            }
        }
        if (focus.Window == 0 || focus.Process == 0 || focus.Control == 0 || Detect(focus.Name) is not Target mode || deadline.Expired) return false;
        Change? ReadAndConvert()
        {
            if (deadline.Expired || desktop.Current != stamp ||
                desktop.Read(true, stamp) is not { Simple: true } clip || clip.Stamp != stamp ||
                deadline.Expired || clip.Text.Length is 0 or > 12000) return null;
            var data = Automatic.Convert(clip.Text, mode);
            return data == null ? null : new(clip, data, focus, deadline, Allowed);
        }
        Change? change = worker == null ? ReadAndConvert() : worker.Run(ReadAndConvert, deadline);
        if (change == null || !Enabled || deadline.Expired || desktop.Active() != focus ||
            desktop.Current != stamp || deadline.Expired || permitted?.Invoke() == false) return false;
        var result = desktop.Replace(change);
        if (!result.Success)
        {
            if (result.State is WriteState.Failed or WriteState.Applied)
                Abandon(stamp, result.Stamp, Warning.WriteFailed);
            if (result.State == WriteState.RolledBack) Notice = Warning.Recovered;
            return false;
        }
        var temporary = new Clip(result.Stamp, change.After.Text, change.After.Html == null && change.After.SpreadsheetXml == null,
            "PasteLens", change.After.Html, change.After.SpreadsheetXml);
        pending = new(change.Before.Text, temporary, focus, now() + RestoreAfter, now() + RetryWindow);
        return true;
    }
}

public static class Automatic
{
    public static Payload? Convert(string text, Target mode)
    {
        if (text.Length is 0 or > 12000) return null;
        try { return Writer.Build(text, mode, false, true); }
        catch (ArgumentException) { return null; }
    }
}

public static class Shortcut
{
    // Ignore injected, lower-integrity injected, Alt-context and key-up flags
    // before querying modifiers. A physical extended key may have bit 0 set.
    public static bool Matches(int key, int flags, Func<int, bool> down) =>
        key == 86 && (flags & (0x02 | 0x10 | 0x20 | 0x80)) == 0 && down(17) && !down(18) && !down(16) && !down(91) && !down(92);
}
