namespace PasteLens;

// All parts, including rollback buffers, must be allocated before entering Commit.
// Only one destination-specific rich variant may accompany fallback Unicode text.
public enum Part { Private, Html, Spreadsheet, Text }
public interface ITransfer
{
    bool Clear(bool rollback);
    bool Send(Part part, bool rollback);
}
public static class Transfer
{
    public static WriteState Commit(ITransfer clipboard, Part? rich, Part? previousRich)
    {
        static bool Valid(Part? part) => part is null or Part.Html or Part.Spreadsheet;
        if (!Valid(rich) || !Valid(previousRich) || !clipboard.Clear(false)) return WriteState.Unavailable;
        if (clipboard.Send(Part.Private, false) &&
            (!rich.HasValue || clipboard.Send(rich.Value, false)) &&
            clipboard.Send(Part.Text, false)) return WriteState.Applied;

        // Clear any fragment before recovering. Attempt all recovery parts even
        // after a failure so the fallback Unicode source still has a chance.
        bool recovered = clipboard.Clear(true);
        recovered &= clipboard.Send(Part.Private, true);
        if (previousRich.HasValue) recovered &= clipboard.Send(previousRich.Value, true);
        recovered &= clipboard.Send(Part.Text, true);
        return recovered ? WriteState.RolledBack : WriteState.Failed;
    }
}
