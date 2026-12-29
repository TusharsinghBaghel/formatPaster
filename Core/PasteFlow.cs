namespace PasteLens;

// Opaque native arguments live only for the current invocation. The original physical
// event is forwarded exactly once. There is no synthetic key injection or replay.
public readonly record struct HookMessage(int Code, nint Message, nint Info);
public sealed class PasteFlow(Session session, Func<HookMessage, nint> next)
{
    bool forwarding;
    public nint Relay(HookMessage message, bool paste, Stamp? staged = null)
    {
        if (!paste || forwarding) return next(message);
        forwarding = true;
        bool prepared = false, accepted = false;
        try
        {
            try { prepared = session.Prepare(staged); }
            catch (Exception) { /* Preparation cannot consume the physical event. */ }
            nint result = next(message);
            accepted = result == 0;
            return result;
        }
        finally
        {
            // A downstream hook suppressed this event. Nothing should wait for the
            // ordinary restore timer, but a fresh copy and a clipboard lock still win.
            if (prepared && !accepted) session.Tick(true);
            forwarding = false;
        }
    }
}
