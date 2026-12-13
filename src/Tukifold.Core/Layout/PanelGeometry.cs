namespace Tukifold.Core.Layout;

/// <summary>
/// Sizes the panel window needs in WPF units, derived from a <see cref="PanelLayout"/> computed in physical pixels.
/// The window itself is placed in physical pixels; only its content is laid out with these values.
/// </summary>
/// <param name="Width">Visible panel width in DIP.</param>
/// <param name="Height">Visible panel height in DIP (<see cref="PanelLayout.VisibleRows"/> rows).</param>
/// <param name="CellWidth">One grid cell, same pitch as the desktop (RF-05).</param>
/// <param name="CellHeight">One grid cell, same pitch as the desktop (RF-05).</param>
/// <param name="ContentHeight">All <see cref="PanelLayout.ContentRows"/> rows; taller than <paramref name="Height"/> when the panel scrolls.</param>
/// <param name="InitialScrollOffset">Vertical offset that shows <see cref="PanelLayout.InitialScrollRow"/> at the top.</param>
public sealed record PanelGeometry(
    double Width,
    double Height,
    double CellWidth,
    double CellHeight,
    double ContentHeight,
    double InitialScrollOffset)
{
    /// <param name="physical">Layout computed in physical pixels of the folder's monitor.</param>
    /// <param name="scale">That monitor's physical pixels per DIP (1.0 at 100 %, 1.5 at 150 %).</param>
    /// <remarks>Derived from the bounds instead of re-scaling the spacing, so cells always tile the window exactly.</remarks>
    public static PanelGeometry FromPhysical(PanelLayout physical, double scale)
    {
        ArgumentNullException.ThrowIfNull(physical);

        GridRect bounds = DpiScaling.ToDip(physical.Bounds, scale);

        double cellWidth = bounds.Width / physical.Columns;
        double cellHeight = bounds.Height / physical.VisibleRows;

        return new PanelGeometry(
            bounds.Width,
            bounds.Height,
            cellWidth,
            cellHeight,
            cellHeight * physical.ContentRows,
            cellHeight * physical.InitialScrollRow);
    }
}
