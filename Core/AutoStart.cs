using Microsoft.Win32;

namespace Corrector;

/// <summary>Lancement de Corrector avec Windows (clé HKCU\...\Run, sans droits admin).</summary>
internal static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Corrector";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) != null;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key == null) return;

        if (enabled && Environment.ProcessPath is { } exe)
            key.SetValue(ValueName, $"\"{exe}\"");
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>Si l'exe a été déplacé, remet à jour le chemin enregistré.</summary>
    public static void Refresh()
    {
        if (IsEnabled()) Set(true);
    }
}
