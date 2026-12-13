using Windows.Win32;
using Windows.Win32.Foundation;

namespace Tukifold.Shell.Windowing;

public static class Foreground
{
    /// <summary>Activates the panel so it receives the keyboard (Esc to close).</summary>
    /// <remarks>
    /// A background process cannot normally take the foreground. This works because the launcher, which got the
    /// foreground right from the double-click, called <c>AllowSetForegroundWindow</c> with our PID before sending the
    /// request (R4, ADR 0011). Returns <see langword="false"/> if Windows refused anyway.
    /// </remarks>
    public static bool Bring(nint hwnd) => PInvoke.SetForegroundWindow(new HWND(hwnd));

    /// <summary>
    /// Passes this process's right to take the foreground on to whichever process asks next. Used by a second App
    /// instance (the user opened Tukifold from Start while it was already running) right before it asks the resident
    /// process to show Settings, the same hand-over the launcher does for panels (R4).
    /// </summary>
    public static bool AllowAny() => PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
}
