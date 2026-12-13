namespace Tukifold.Core.Layout;

/// <summary>Timing and origin of the panel's opening animation (F4): it grows out of the folder's own cell.</summary>
public static class PanelOpening
{
    /// <summary>Short enough to never feel like waiting; the panel is already on screen when it starts (RNF-01).</summary>
    public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(140);

    /// <summary>Scale of the content on the first frame; 1 at the end.</summary>
    public const double InitialScale = 0.86;

    /// <summary>
    /// Point the content scales from, relative to the visible panel (0,0 top-left, 1,1 bottom-right): the outer corner
    /// of the anchor cell, i.e. the corner the panel grows away from. With the anchor scrolled out of view it is
    /// clamped to the nearest edge.
    /// </summary>
    public static (double X, double Y) Origin(PanelLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);

        int column = layout.Direction.Horizontal == HorizontalGrowth.Right ? layout.AnchorColumn : layout.AnchorColumn + 1;
        int visibleRow = layout.AnchorRow - layout.InitialScrollRow;
        int row = layout.Direction.Vertical == VerticalGrowth.Down ? visibleRow : visibleRow + 1;

        return (
            Math.Clamp((double)column / Math.Max(1, layout.Columns), 0, 1),
            Math.Clamp((double)row / Math.Max(1, layout.VisibleRows), 0, 1));
    }
}
