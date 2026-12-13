namespace Tukifold.Core.Layout;

/// <summary>
/// Result of <see cref="PanelLayoutCalculator"/>. Cell coordinates are in content space: column 0 is the left edge,
/// row 0 is the top of the scrollable content (which can be taller than <see cref="VisibleRows"/>).
/// </summary>
public sealed record PanelLayout
{
    public required int Columns { get; init; }
    public required int VisibleRows { get; init; }
    public required int ContentRows { get; init; }
    public required GrowDirection Direction { get; init; }

    /// <summary>Panel rectangle on screen, in the unit of the request.</summary>
    public required GridRect Bounds { get; init; }

    /// <summary>Cell reserved for the folder itself, so it stays under the user's cursor as the visual anchor.</summary>
    public required int AnchorColumn { get; init; }

    public required int AnchorRow { get; init; }

    /// <summary>First content row to show when the panel opens; keeps the anchor visible when growing up.</summary>
    public required int InitialScrollRow { get; init; }

    public bool IsScrollable => ContentRows > VisibleRows;

    /// <summary>Number of app cells in the content (all cells minus the anchor).</summary>
    public int ItemCapacity => (Columns * ContentRows) - 1;

    /// <summary>Row-major position of an app in content space, skipping the anchor cell.</summary>
    public (int Column, int Row) GetItemCell(int itemIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(itemIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(itemIndex, ItemCapacity);

        int anchorLinear = (AnchorRow * Columns) + AnchorColumn;
        int linear = itemIndex < anchorLinear ? itemIndex : itemIndex + 1;
        return (linear % Columns, linear / Columns);
    }
}
