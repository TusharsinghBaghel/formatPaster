using PasteLens;
class Fake : IDesktop
{
    public long Time;
    public nint Owner=100; public Action<Fake>? OnRead; public int FocusDelay;
    public Focus Window = new(1, 42, "WINWORD");
    public uint Version { get; set; } = 1;
    public string Text = "# Heading";
    public bool Locked, Simple = true, Switch, Change;
    public int Reads, Writes, Delay;
    public Focus Active(){Time+=FocusDelay;return Window;}
    public Clip? Read() { Time += Delay; Reads++; OnRead?.Invoke(this); return Locked ? null : new(Version, Text, Simple, "Unicode"); }
    public uint Replace(uint expected, Payload data, Focus? target)
    {
        if (Change) Version++;
        if (Switch) Window = default;
        if (Locked || expected != Version || target != null && Window != target) return 0;
        Writes++; Text = data.Text; return ++Version;
    }
}
