namespace Corrector;

/// <summary>Fenêtre invisible (message-only) qui reçoit WM_HOTKEY.</summary>
internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int HotkeyId = 0xC0DE;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    public event Action? Pressed;

    public HotkeyWindow()
    {
        CreateHandle(new CreateParams { Parent = HWND_MESSAGE });
    }

    public bool Register(uint modifiers, Keys key)
    {
        Unregister();
        return NativeMethods.RegisterHotKey(Handle, HotkeyId, modifiers | NativeMethods.MOD_NOREPEAT, (uint)key);
    }

    public void Unregister() => NativeMethods.UnregisterHotKey(Handle, HotkeyId);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam == (IntPtr)HotkeyId)
        {
            Pressed?.Invoke();
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            Unregister();
            DestroyHandle();
        }
    }
}
