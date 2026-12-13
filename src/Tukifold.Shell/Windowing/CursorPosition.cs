using System.Drawing;
using Windows.Win32;

namespace Tukifold.Shell.Windowing;

public static class CursorPosition
{
    /// <summary>Cursor in physical screen pixels (the process is PerMonitorV2), or <see langword="null"/> if Windows refuses.</summary>
    /// <remarks>Fails on the secure desktop or when the input desktop is not ours, e.g. while the workstation is locked.</remarks>
    public static (int X, int Y)? TryGet() =>
        PInvoke.GetCursorPos(out Point point) ? (point.X, point.Y) : null;
}
