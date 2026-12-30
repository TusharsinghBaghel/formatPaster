namespace PasteLens;

public static class FocusPolicy
{
    // Class names and flag bits are metadata. Never ask a foreign control for text.
    public static bool Allowed(string? windowClass, string? controlClass, int guiFlags, long? style)
    {
        const int movingOrMenu = 0x02 | 0x04 | 0x08 | 0x10;
        const int password = 0x20; // ES_PASSWORD only has this meaning for edit controls.
        if ((guiFlags & movingOrMenu) != 0 || !style.HasValue || string.IsNullOrEmpty(windowClass) ||
            string.IsNullOrEmpty(controlClass) || windowClass is "#32768" or "#32770" ||
            controlClass is "#32768" or "#32770") return false;
        bool edit = controlClass.Equals("Edit", StringComparison.OrdinalIgnoreCase) ||
            controlClass.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase) ||
            controlClass.Contains(".Edit.", StringComparison.OrdinalIgnoreCase);
        return !edit || (style.Value & password) == 0;
    }
}
