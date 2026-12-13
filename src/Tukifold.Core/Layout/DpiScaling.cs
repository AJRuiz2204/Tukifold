namespace Tukifold.Core.Layout;

/// <summary>
/// Physical pixels ↔ WPF device-independent pixels (1/96 inch). The scale is the one of the folder's monitor, never a
/// process-wide value: with PerMonitorV2 each monitor can have its own (R1, RNF-04).
/// </summary>
public static class DpiScaling
{
    /// <summary>Physical pixels per DIP at 100 %.</summary>
    public const double DefaultDpi = 96;

    public static double ToDip(double physical, double scale)
    {
        EnsureValidScale(scale);
        return physical / scale;
    }

    public static GridRect ToDip(GridRect physical, double scale)
    {
        EnsureValidScale(scale);
        return new GridRect(physical.X / scale, physical.Y / scale, physical.Width / scale, physical.Height / scale);
    }

    private static void EnsureValidScale(double scale)
    {
        if (!double.IsFinite(scale) || scale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "The DPI scale must be a positive finite number.");
        }
    }
}
