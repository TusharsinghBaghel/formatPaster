namespace PasteLens;

// Each part must be fully allocated before entering Commit. The adapter transfers ownership
// only on successful publication. Rich information goes ahead of the fallback text.
public enum Part { Private, Html, Text }
public interface ITransfer
{
    bool Clear(bool rollback);
    bool Send(Part part, bool rollback);
}
public static class Transfer
{
    public static WriteState Commit(ITransfer clipboard, bool rich, bool previousRich)
    {
        if (!clipboard.Clear(false)) return WriteState.Unavailable;
        if (clipboard.Send(Part.Private, false) &&
            (!rich || clipboard.Send(Part.Html, false)) &&
            clipboard.Send(Part.Text, false)) return WriteState.Applied;

        // A partially published HTML fragment must not remain alongside the recovered text.
        // Deliberately attempt every recovery part even if an earlier one failed.
        bool recovered = clipboard.Clear(true);
        recovered &= clipboard.Send(Part.Private, true);
        if (previousRich) recovered &= clipboard.Send(Part.Html, true);
        recovered &= clipboard.Send(Part.Text, true);
        return recovered ? WriteState.RolledBack : WriteState.Failed;
    }
}
