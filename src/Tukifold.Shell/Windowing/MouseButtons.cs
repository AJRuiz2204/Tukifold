using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tukifold.Shell.Windowing;

/// <summary>Physical state of the mouse, read on demand. No hook: ADR 0009 rules global hooks out of v1.0.</summary>
public static class MouseButtons
{
    /// <summary>
    /// Whether the primary button is held down right now, anywhere on screen. <c>GetAsyncKeyState</c> reports physical
    /// buttons, so the user's "swap buttons" setting decides which one is primary.
    /// </summary>
    /// <remarks>
    /// The high bit is "down now"; the low bit (pressed since the last call) is shared process-wide and unreliable.
    /// </remarks>
    public static bool IsPrimaryDown()
    {
        bool swapped = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_SWAPBUTTON) != 0;
        VIRTUAL_KEY key = swapped ? VIRTUAL_KEY.VK_RBUTTON : VIRTUAL_KEY.VK_LBUTTON;

        return (PInvoke.GetAsyncKeyState((int)key) & 0x8000) != 0;
    }
}
