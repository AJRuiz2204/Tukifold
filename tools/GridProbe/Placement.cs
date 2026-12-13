using System.Drawing;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace GridProbe;

internal sealed record IconPlacement(
    int ScreenX,
    int ScreenY,
    nint Monitor,
    uint Dpi,
    double DipX,
    double DipY);

internal static unsafe class Placement
{
    // View coordinates are physical pixels relative to the SHELLDLL_DefView client area (R1), so ClientToScreen
    // on that window is what makes them screen coordinates, including negative ones on a monitor to the left.
    public static IconPlacement Resolve(nint viewHwnd, int viewX, int viewY)
    {
        // CsWin32 maps POINT to System.Drawing.Point.
        Point point = new(viewX, viewY);
        if (!PInvoke.ClientToScreen(new HWND(viewHwnd), &point))
        {
            throw new InvalidOperationException("ClientToScreen failed");
        }

        HMONITOR monitor = PInvoke.MonitorFromPoint(point, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);

        uint dpi = 96;
        HRESULT hr = PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint dpiX, out _);
        if (hr.Succeeded && dpiX != 0)
        {
            dpi = dpiX;
        }

        return new IconPlacement(
            point.X,
            point.Y,
            (nint)monitor.Value,
            dpi,
            point.X * 96.0 / dpi,
            point.Y * 96.0 / dpi);
    }
}
