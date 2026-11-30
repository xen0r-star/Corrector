namespace Corrector;

internal static class HotkeyFormat
{
    public static string Format(uint mods, Keys key)
    {
        var parts = new List<string>();
        if ((mods & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
        if ((mods & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
        if ((mods & NativeMethods.MOD_SHIFT) != 0) parts.Add("Maj");
        if ((mods & NativeMethods.MOD_WIN) != 0) parts.Add("Win");
        if (key != Keys.None) parts.Add(key == Keys.Space ? "Espace" : key.ToString());
        return string.Join(" + ", parts);
    }
}
