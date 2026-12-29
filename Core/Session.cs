namespace PasteLens;

public readonly record struct Focus(nint Window, uint Process, string Name);
public record Clip(uint Version, string Text, bool Simple, string Formats);
public interface IDesktop
{
    Focus Active();
    Clip? Read();
    // Compare sequence and focus under the clipboard lock before replacing.
    uint Replace(uint expected, Payload data, Focus? target);
    uint Version { get; }
}
public sealed class Session(IDesktop desktop, Func<long> now)
{
    (Clip Original, uint Version, long Due)? pending;
    public static Target? Detect(string name) => name.ToLowerInvariant() switch
    {
        "winword" => Target.Word,
        "excel" => Target.Excel,
        "notepad" => Target.Plain,
        "whatsapp" => Target.WhatsApp,
        _ => null
    };
    public bool Busy => pending != null;
    public bool Enabled { get; set; }
    public void Tick(bool force = false)
    {
        if (pending is not { } p) return;
        if (desktop.Version != p.Version) { pending = null; return; }
        if (!force && now() < p.Due) return;
        if (desktop.Replace(p.Version, new(p.Original.Text, null, []), null) != 0) pending = null;
    }
    public bool Prepare()
    {
        if (!Enabled) return false;
        if (Busy)
        {
            Tick(true);
            if (Busy) return false;
        }
        long start = now();
        var focus = desktop.Active();
        if (Detect(focus.Name) is not Target mode || focus.Window == 0) return false;
        if (desktop.Read() is not { Simple: true } clip || clip.Text.Length is 0 or > 12000) return false;
        var doc = Reader.Read(clip.Text, false);
        if (doc.Notes.Any(note => !note.StartsWith("Terminal colour"))) return false;
        bool structured = doc.Blocks.Any(b => b is Grid or Code or Line { Level: > 0 } or Line { Marker.Length: > 0 });
        if (!structured && !clip.Text.Contains("**") && !clip.Text.Contains("](")) return false;
        if (mode == Target.Excel && doc.Blocks.Any(b => b is not Grid and not Line { Text: "" })) return false;
        var data = Writer.Make(clip.Text, mode, false);
        if (data.Html == null && data.Text == clip.Text || now() - start > 35 || desktop.Active() != focus) return false;
        uint version = desktop.Replace(clip.Version, data, focus);
        if (version == 0) return false;
        pending = (clip, version, now() + 1350);
        return true;
    }
}

public static class Shortcut
{
    // Only query modifiers after identifying a physical V key-down.
    public static bool Matches(int key, int flags, Func<int, bool> down) =>
        key == 86 && (flags & 0x10) == 0 && down(17) && !down(18) && !down(16) && !down(91) && !down(92);
}
