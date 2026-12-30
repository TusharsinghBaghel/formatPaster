using System.Globalization;
namespace PasteLens;

// Remember only the latest manual replacement. A second conversion of its
// Unicode fallback could discard Word structure or guard Excel fields twice.
public readonly record struct StagedFormat(Stamp Stamp, Target Profile);

// Metadata only. No clipboard contents or window titles are retained here.
public readonly record struct PreviewContext(nint Window, Focus? Origin)
{
    public Target Profile => Session.Detect(Origin?.Name) ?? Target.Plain;
    public static PreviewContext Capture(IDesktop desktop, nint foreground)
    {
        Focus? focus = null;
        try
        {
            var current = desktop.Active();
            if (current.Window != 0 && current.Process != 0 && current.Control != 0) focus = current;
        }
        catch (Exception) { /* Protected windows can still use explicit plain preview. */ }
        return new(foreground, focus);
    }

    public bool Matches(IDesktop desktop, nint foreground, Stamp requested) =>
        requested.Valid && foreground == Window && (Origin == null || Origin.Value.Window == Window) &&
        Capture(desktop, foreground) == this && desktop.Current == requested;

    public static Payload? Render(Clip clip, Target profile, bool infer, StagedFormat? previous) =>
        clip.Stamp.Valid && previous == new StagedFormat(clip.Stamp, profile) ? null :
            profile == Target.Markdown ? MarkdownSource.FromClipboard(clip, infer) : Writer.Make(clip.Text, profile, infer);

    public static string VisibleText(string source)
    {
        const int limit = 24000;
        if (source.Length <= limit) return source;
        int end = 0;
        while (end < limit)
        {
            int length = StringInfo.GetNextTextElementLength(source.AsSpan(end));
            if (end + length > limit) break;
            end += length;
        }
        return source[..end] + "\r\n… preview truncated";
    }
}
