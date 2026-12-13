using System.Drawing;
using Tukifold.Core.Layout;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace Tukifold.Shell.Desktop;

/// <summary>A monitor in physical pixels. <see cref="WorkArea"/> excludes the taskbar and is where the panel must fit (R7).</summary>
public sealed record MonitorInfo(nint Handle, GridRect Bounds, GridRect WorkArea, uint Dpi)
{
    private const uint DefaultDpi = 96;

    /// <summary>Physical pixels per DIP on this monitor; divide physical coordinates by it to get WPF units (R1).</summary>
    public double Scale => Dpi / (double)DefaultDpi;

    /// <summary>Monitor that contains the point, or the nearest one when the point falls between monitors.</summary>
    /// <remarks>Falling back to 96 keeps the panel usable (just mis-scaled) instead of failing the whole open.</remarks>
    public static unsafe MonitorInfo FromPoint(int x, int y)
    {
        HMONITOR monitor = PInvoke.MonitorFromPoint(new Point(x, y), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);

        MONITORINFO info = new() { cbSize = (uint)sizeof(MONITORINFO) };
        if (!PInvoke.GetMonitorInfo(monitor, ref info))
        {
            throw new InvalidOperationException($"GetMonitorInfo failed for monitor 0x{(nint)monitor.Value:X}.");
        }

        uint dpi = PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint dpiX, out _).Succeeded && dpiX > 0
            ? dpiX
            : DefaultDpi;

        return new MonitorInfo((nint)monitor.Value, ToGridRect(info.rcMonitor), ToGridRect(info.rcWork), dpi);
    }

    private static GridRect ToGridRect(RECT rect) => new(rect.left, rect.top, rect.Width, rect.Height);
}
