using System.Text.Json;
using System.Text.RegularExpressions;

namespace PasteLens.Ai;

public enum Choice { Keep, Header, Data }
public enum AssistState { Suggested, NoSuggestion, Invalid, Stale, Unavailable, TimedOut, Cancelled }
public sealed record AssistResult(AssistState State, Choice? Choice = null, Payload? Output = null);

// Only a standalone, unruled, rectangular selection qualifies. The small model
// decides whether the first row is a header. It cannot define or edit cells.
public sealed class TableCandidate
{
    public const int MaxUnits = 640;
    static readonly Regex Gaps = new(" {2,}", RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);
    readonly string[][] rows;

    TableCandidate(string[][] rows) => this.rows = rows;

    public static TableCandidate? Find(Clip clip)
    {
        if (!clip.Simple || clip.IncomingHtml != null || clip.Text.Length is 0 or > MaxUnits) return null;
        string source = clip.Text.ReplaceLineEndings("\n");
        if (source.AsSpan().IndexOfAny('|', '\t', '<') >= 0 || source.Contains("[INST]", StringComparison.OrdinalIgnoreCase) ||
            source.Any(c => c is not '\n' && char.IsControl(c))) return null;
        var lines = source.EndsWith('\n') ? source[..^1].Split('\n') : source.Split('\n');
        if (lines.Length is < 3 or > 8 || lines.Any(l => l.Length == 0 || l[0] == ' ' || l[^1] == ' ')) return null;
        Document doc;
        try { doc = Reader.Read(source, false); }
        catch (ArgumentException) { return null; }
        if (doc.Blocks.Any(b => b is Grid or Code || b is Line line && (line.Level != 0 || line.Marker.Length != 0))) return null;
        var rows = lines.Select(l => Gaps.Split(l)).ToArray();
        int width = rows[0].Length;
        if (width is < 2 or > 4 || rows.Any(r => r.Length != width || r.Any(s => s.Length > 72))) return null;
        return new(rows);
    }

    public static bool Supports(Target target) => target is Target.Word or Target.Excel or Target.Markdown;

    internal string Data => JsonSerializer.Serialize(rows, new JsonSerializerOptions
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    });

    internal Payload Format(Target target, Choice choice) => Writer.RenderTableSuggestion(rows, target, choice == Choice.Header);
}

public interface ITableModel
{
    Task<string?> Classify(string rows, CancellationToken stopping);
}

public static class TableAssist
{
    public static readonly TimeSpan Budget = TimeSpan.FromSeconds(4);

    public static async Task<AssistResult> RequestAsync(TableCandidate candidate, Target target, ITableModel model,
        Func<bool> isCurrent, CancellationToken stopping, TimeSpan? budget = null)
    {
        AssistResult State(AssistState state) => new(state);
        if (stopping.IsCancellationRequested) return State(AssistState.Cancelled);
        if (!TableCandidate.Supports(target) || !isCurrent()) return State(AssistState.Stale);
        using var timer = new CancellationTokenSource(budget ?? Budget);
        using var request = CancellationTokenSource.CreateLinkedTokenSource(stopping, timer.Token);
        try
        {
            var answer = await model.Classify(candidate.Data, request.Token).WaitAsync(request.Token);
            if (stopping.IsCancellationRequested) return State(AssistState.Cancelled);
            if (timer.IsCancellationRequested) return State(AssistState.TimedOut);
            if (!isCurrent()) return State(AssistState.Stale);
            var choice = answer?.Trim() switch { "0" => Choice.Keep, "1" => Choice.Header, "2" => Choice.Data, _ => (Choice?)null };
            if (choice == null) return State(answer == null ? AssistState.Unavailable : AssistState.Invalid);
            if (choice == Choice.Keep) return new(AssistState.NoSuggestion, choice);
            return new(AssistState.Suggested, choice, candidate.Format(target, choice.Value));
        }
        catch (OperationCanceledException)
        {
            return State(stopping.IsCancellationRequested ? AssistState.Cancelled : AssistState.TimedOut);
        }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or ArgumentException)
        {
            return State(AssistState.Unavailable);
        }
    }
}
