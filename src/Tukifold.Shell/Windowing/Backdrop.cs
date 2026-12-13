using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;

namespace Tukifold.Shell.Windowing;

/// <summary>Windows 11 Acrylic, dark frame and rounded corners for the panel window.</summary>
/// <remarks>
/// DWM only draws a system backdrop behind a non-layered window whose client area is transparent with the frame
/// extended into it; a WPF window with <c>AllowsTransparency=true</c> is layered and shows no Acrylic.
/// </remarks>
public static class Backdrop
{
    /// <remarks>
    /// Each call is best effort: older builds reject attributes they do not know (the backdrop type needs 22H2),
    /// and the panel is still usable with a plain background.
    /// </remarks>
    public static void Apply(nint hwnd, bool dark)
    {
        HWND window = new(hwnd);

        _ = SetAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, dark ? 1 : 0);
        _ = SetAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, (int)DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND);
        _ = SetAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_SYSTEMBACKDROP_TYPE, (int)DWM_SYSTEMBACKDROP_TYPE.DWMSBT_TRANSIENTWINDOW);
    }

    /// <summary>
    /// Dark or light window frame and system backdrop tint, on its own: for windows whose backdrop someone else applies
    /// (the Settings window, where WPF-UI picks the frame from its global theme rather than from Tukifold's setting).
    /// </summary>
    public static void SetDarkMode(nint hwnd, bool dark) =>
        _ = SetAttribute(new HWND(hwnd), DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, dark ? 1 : 0);

    private static unsafe HRESULT SetAttribute(HWND window, DWMWINDOWATTRIBUTE attribute, int value) =>
        PInvoke.DwmSetWindowAttribute(window, attribute, &value, sizeof(int));
}
