using Tukifold.Core.Layout;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tukifold.Shell.Windowing;

public static class WindowPlacement
{
    /// <summary>
    /// Moves and sizes a window in physical screen pixels. WPF's <c>Left</c>/<c>Top</c> are DIP relative to the DPI the
    /// window had when it was created, which is wrong across monitors with different scales (R1).
    /// </summary>
    /// <remarks>Neither activates nor changes the z-order: activation is <see cref="Foreground.Bring"/>'s job (R4).</remarks>
    public static bool SetBounds(nint hwnd, GridRect physical) =>
        PInvoke.SetWindowPos(
            new HWND(hwnd),
            HWND.Null,
            (int)Math.Round(physical.X),
            (int)Math.Round(physical.Y),
            (int)Math.Round(physical.Width),
            (int)Math.Round(physical.Height),
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER);
}
