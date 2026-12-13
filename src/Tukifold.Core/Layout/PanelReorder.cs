namespace Tukifold.Core.Layout;

/// <summary>Reordering apps by dragging them onto another cell of the open panel (RF-10).</summary>
public static class PanelReorder
{
    /// <summary>
    /// Content cell under a point given in panel content coordinates (DIP, scroll included), or <see langword="null"/>
    /// if the point is outside the grid.
    /// </summary>
    public static (int Column, int Row)? CellAt(PanelLayout layout, double x, double y, double cellWidth, double cellHeight)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!(cellWidth > 0) || !(cellHeight > 0) || !double.IsFinite(x) || !double.IsFinite(y) || x < 0 || y < 0)
        {
            return null;
        }

        int column = (int)Math.Floor(x / cellWidth);
        int row = (int)Math.Floor(y / cellHeight);
        return column < layout.Columns && row < layout.ContentRows ? (column, row) : null;
    }

    /// <summary>
    /// Index in <c>Items</c> that an app dropped on the cell should end up at. Inverse of
    /// <see cref="PanelLayout.GetItemCell"/>: the anchor cell holds no app and is skipped. <see langword="null"/> for
    /// the anchor cell itself or a cell outside the grid; an empty cell after the last app means "move to the end".
    /// </summary>
    public static int? TargetIndex(PanelLayout layout, int column, int row, int itemCount)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);

        if (itemCount == 0 || column < 0 || row < 0 || column >= layout.Columns || row >= layout.ContentRows)
        {
            return null;
        }

        int linear = (row * layout.Columns) + column;
        int anchorLinear = (layout.AnchorRow * layout.Columns) + layout.AnchorColumn;
        if (linear == anchorLinear)
        {
            return null;
        }

        int index = linear < anchorLinear ? linear : linear - 1;
        return Math.Min(index, itemCount - 1);
    }

    /// <summary>
    /// A copy of <paramref name="items"/> with the element at <paramref name="from"/> moved so that it ends up at
    /// <paramref name="to"/>; the others keep their relative order.
    /// </summary>
    public static IReadOnlyList<T> Move<T>(IReadOnlyList<T> items, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(from, items.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(to);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(to, items.Count);

        List<T> result = items.ToList();
        T? moved = result[from];
        result.RemoveAt(from);
        result.Insert(to, moved);
        return result;
    }
}
