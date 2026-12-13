namespace Tukifold.Core.Layout;

/// <summary>Keys that move the keyboard focus between the cells of an open panel (RNF-08).</summary>
public enum PanelNavigationKey
{
    Left,
    Right,
    Up,
    Down,
    Home,
    End,
    PageUp,
    PageDown,
}

/// <summary>
/// Keyboard navigation inside a panel (RNF-08, RF-16). A position is an app index in <c>Items</c> order (0-based), or
/// <see cref="Anchor"/> for the folder's own cell (ADR 0007). Only occupied cells can be reached: the apps and the
/// anchor; empty cells after the last app are skipped. Positions never wrap past the first or last cell.
/// </summary>
public static class PanelNavigation
{
    /// <summary>The folder cell, which holds no app (clicking it closes the panel).</summary>
    public const int Anchor = -1;

    /// <summary>
    /// The position the focus moves to from <paramref name="current"/>. Left/Right follow reading order (row by row,
    /// so every cell is reachable with one key); Up/Down keep the column, falling back to the nearest occupied cell of
    /// the next row that has one; PageUp/PageDown jump <see cref="PanelLayout.VisibleRows"/> rows; Home/End go to the
    /// first and last app (the anchor if there are none). Returns <paramref name="current"/> when there is nowhere to go.
    /// </summary>
    /// <param name="itemCount">Apps shown in the panel; at most <see cref="PanelLayout.ItemCapacity"/>.</param>
    /// <remarks>A stale position (the panel was refreshed with fewer apps): start again from the first cell.</remarks>
    public static int Move(PanelLayout layout, int itemCount, int current, PanelNavigationKey key)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);
        itemCount = Math.Min(itemCount, layout.ItemCapacity);
        if (current != Anchor && (current < 0 || current >= itemCount))
        {
            return itemCount > 0 ? 0 : Anchor;
        }

        return key switch
        {
            PanelNavigationKey.Home => itemCount > 0 ? 0 : Anchor,
            PanelNavigationKey.End => itemCount > 0 ? itemCount - 1 : Anchor,
            PanelNavigationKey.Left => Step(layout, itemCount, current, -1),
            PanelNavigationKey.Right => Step(layout, itemCount, current, +1),
            PanelNavigationKey.Up => Vertical(layout, itemCount, current, -1, 1),
            PanelNavigationKey.Down => Vertical(layout, itemCount, current, +1, 1),
            PanelNavigationKey.PageUp => Vertical(layout, itemCount, current, -1, Math.Max(1, layout.VisibleRows)),
            PanelNavigationKey.PageDown => Vertical(layout, itemCount, current, +1, Math.Max(1, layout.VisibleRows)),
            _ => current,
        };
    }

    /// <summary>
    /// App index for a digit key 1–9 (RF-16): "1" is the first app in <c>Items</c> order, whatever cell it sits in.
    /// <see langword="null"/> for any other digit or when the panel has fewer apps.
    /// </summary>
    public static int? ItemForDigit(int digit, int itemCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);
        return digit is >= 1 and <= 9 && digit <= itemCount ? digit - 1 : null;
    }

    /// <summary>Content cell of a position: the anchor cell or the app's cell from <see cref="PanelLayout.GetItemCell"/>.</summary>
    public static (int Column, int Row) CellOf(PanelLayout layout, int position)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return position == Anchor ? (layout.AnchorColumn, layout.AnchorRow) : layout.GetItemCell(position);
    }

    /// <summary>Position of the occupied cell at a content cell, or <see langword="null"/> if the cell is empty or outside.</summary>
    public static int? PositionAt(PanelLayout layout, int itemCount, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (column < 0 || row < 0 || column >= layout.Columns || row >= layout.ContentRows)
        {
            return null;
        }

        if (column == layout.AnchorColumn && row == layout.AnchorRow)
        {
            return Anchor;
        }

        int linear = (row * layout.Columns) + column;
        int anchorLinear = (layout.AnchorRow * layout.Columns) + layout.AnchorColumn;
        int index = linear < anchorLinear ? linear : linear - 1;
        return index < Math.Min(itemCount, layout.ItemCapacity) ? index : null;
    }

    private static int Step(PanelLayout layout, int itemCount, int current, int direction)
    {
        (int column, int row) = CellOf(layout, current);
        int cells = layout.Columns * layout.ContentRows;
        for (int linear = (row * layout.Columns) + column + direction; linear >= 0 && linear < cells; linear += direction)
        {
            if (PositionAt(layout, itemCount, linear % layout.Columns, linear / layout.Columns) is { } position)
            {
                return position;
            }
        }

        return current;
    }

    /// <remarks>
    /// From the target row back toward the current one for page jumps, onward past empty rows for single steps:
    /// either way the first row with an occupied cell wins, and in it the cell closest to the current column.
    /// </remarks>
    private static int Vertical(PanelLayout layout, int itemCount, int current, int direction, int rows)
    {
        (int column, int row) = CellOf(layout, current);
        int target = Math.Clamp(row + (direction * rows), 0, layout.ContentRows - 1);
        if (target == row)
        {
            return current;
        }

        IEnumerable<int> rowOrder = rows > 1
            ? Enumerable.Range(0, Math.Abs(target - row)).Select(i => target - (direction * i))
            : Enumerable.Range(0, layout.ContentRows).Select(i => target + (direction * i)).TakeWhile(r => r >= 0 && r < layout.ContentRows);

        foreach (int candidateRow in rowOrder)
        {
            if (NearestInRow(layout, itemCount, candidateRow, column) is { } position)
            {
                return position;
            }
        }

        return current;
    }

    /// <remarks>Distance 0 first, then left before right, like a column that ran short of apps.</remarks>
    private static int? NearestInRow(PanelLayout layout, int itemCount, int row, int column)
    {
        for (int distance = 0; distance < layout.Columns; distance++)
        {
            if (PositionAt(layout, itemCount, column - distance, row) is { } left)
            {
                return left;
            }

            if (distance > 0 && PositionAt(layout, itemCount, column + distance, row) is { } right)
            {
                return right;
            }
        }

        return null;
    }
}
