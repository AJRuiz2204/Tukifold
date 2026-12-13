namespace Tukifold.Core.Layout;

/// <summary>Fallback anchor when the Shell cannot tell where the folder icon is (R6): the cell under the cursor.</summary>
public static class AnchorCell
{
    /// <summary>Cell size used when not even the desktop spacing is known, in DIP.</summary>
    public const double FallbackCellDip = 96;

    /// <summary>
    /// A cell of the given size centered on the point. The real grid origin is unknown here, so the panel lines up
    /// with the cursor rather than with the desktop grid.
    /// </summary>
    public static GridRect AroundPoint(double x, double y, double width, double height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        return new GridRect(Math.Round(x - (width / 2)), Math.Round(y - (height / 2)), width, height);
    }

    /// <summary>Fallback cell size in physical pixels for a monitor with the given scale.</summary>
    public static double FallbackSize(double scale) => Math.Round(FallbackCellDip * scale);

    /// <summary>Integer center of a rectangle, for monitor lookups (<c>MonitorFromPoint</c>).</summary>
    public static (int X, int Y) Center(GridRect rect) =>
        ((int)Math.Floor(rect.X + (rect.Width / 2)), (int)Math.Floor(rect.Y + (rect.Height / 2)));
}
