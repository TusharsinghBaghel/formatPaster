using PasteLens;

internal sealed class Fake : IDesktop
{
    public long Time;
    public nint Owner = 100;
    public Action<Fake>? OnRead;
    public Action<Fake>? BeforeOpen;
    public Action<Fake>? AfterCommit;
    public bool AdvanceOnFailure;
    public Action<Fake>? OnCommit { get; set; }
    public int FocusDelay; public bool FailFocus;
    public Focus Window = new(1, 42, "WINWORD", 2);
    public uint Version { get; set; } = 1;
    public Stamp Current => new(Version, Owner);
    public string Text = "# Heading";
    public bool Locked, Simple = true, Switch, Change;
    public int Reads, Writes, Delay;
    public Change? LastChange { get; private set; }
    public string? Html { get; set; }
    public WriteState? Fail { get; set; }
    public Focus Active() { Time += FocusDelay; if (FailFocus) throw new InvalidOperationException(); return Window; }
    public Clip? Read(bool simpleOnly = false, Stamp? expected = null)
    {
        BeforeOpen?.Invoke(this);
        if (expected.HasValue && Current != expected) return null;
        Time += Delay;
        Reads++;
        OnRead?.Invoke(this);
        return Locked || simpleOnly && !Simple ? null : new(Current, Text, Simple, "Unicode");
    }
    public WriteResult Replace(Change change)
    {
        LastChange = change;
        OnCommit?.Invoke(this);
        if (Change) Version++;
        if (Switch) Window = default;
        if (Locked) return new(WriteState.Unavailable);
        if (!Current.Valid || change.Before.Stamp != Current || change.Before.Text != Text ||
            change.Target != null && Window != change.Target || change.Deadline?.Expired == true || change.CanCommit?.Invoke() == false)
            return new(WriteState.Changed);
        if (Fail is { } failure)
        {
            if (failure == WriteState.RolledBack || AdvanceOnFailure) Version++;
            return new(failure, Current);
        }
        Writes++;
        Text = change.After.Text;
        Html = change.After.Html;
        Owner = 101;
        Version++;
        var receipt = Current;
        AfterCommit?.Invoke(this);
        return new(WriteState.Applied, receipt);
    }
}
