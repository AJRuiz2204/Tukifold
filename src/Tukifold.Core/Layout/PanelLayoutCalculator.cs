using Tukifold.Core.Models;

namespace Tukifold.Core.Layout;

/// <summary>
/// Pure layout of the folder panel: size in cells, growth direction and screen rectangle, kept inside the
/// monitor work area (R7). The folder cell is part of the panel and sits in the corner it grows from (ADR 0007).
/// </summary>
public static class PanelLayoutCalculator
{
    public const int AutoMaxColumns = 5;
    public const int AutoMaxRows = 4;

    /// <remarks>A 1x1 panel would only cover the folder icon; always show at least one app slot.</remarks>
    private const int MinCells = 2;

    /// <remarks>Absorbs floating-point noise when a DIP conversion leaves 4.9999999 cells of space.</remarks>
    private const double FitTolerance = 1e-6;

    /// <param name="folderCell">Grid cell of the folder icon: its position plus the desktop spacing as size.</param>
    /// <param name="workArea">Work area (<c>rcWork</c>) of the folder's monitor, same unit as <paramref name="folderCell"/>.</param>
    /// <param name="itemCount">Apps in the folder.</param>
    /// <param name="spec">Folder layout preference.</param>
    /// <remarks>Only moves the panel when the folder cell itself pokes out of the work area (e.g. under the taskbar).</remarks>
    public static PanelLayout Calculate(GridRect folderCell, GridRect workArea, int itemCount, LayoutSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(folderCell.Width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(folderCell.Height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(workArea.Width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(workArea.Height);
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);

        int cells = Math.Max(itemCount + 1, MinCells);
        (int columns, int maxVisibleRows, int minContentRows) = PreferredShape(cells, spec);

        double cellWidth = folderCell.Width;
        double cellHeight = folderCell.Height;

        (AxisGrowth horizontal, int fittedColumns) = ChooseAxis(
            wanted: columns,
            spaceForward: workArea.Right - folderCell.X,
            spaceBackward: folderCell.Right - workArea.X,
            cellSize: cellWidth);
        columns = fittedColumns;

        int contentRows = Math.Max(DivideRoundingUp(cells, columns), minContentRows);
        (AxisGrowth vertical, int visibleRows) = ChooseAxis(
            wanted: Math.Min(contentRows, maxVisibleRows),
            spaceForward: workArea.Bottom - folderCell.Y,
            spaceBackward: folderCell.Bottom - workArea.Y,
            cellSize: cellHeight);

        double width = columns * cellWidth;
        double height = visibleRows * cellHeight;
        double x = horizontal == AxisGrowth.Forward ? folderCell.X : folderCell.Right - width;
        double y = vertical == AxisGrowth.Forward ? folderCell.Y : folderCell.Bottom - height;

        x = ClampInto(x, width, workArea.X, workArea.Right);
        y = ClampInto(y, height, workArea.Y, workArea.Bottom);

        bool growsUp = vertical == AxisGrowth.Backward;
        return new PanelLayout
        {
            Columns = columns,
            VisibleRows = visibleRows,
            ContentRows = contentRows,
            Direction = new GrowDirection(
                horizontal == AxisGrowth.Forward ? HorizontalGrowth.Right : HorizontalGrowth.Left,
                growsUp ? VerticalGrowth.Up : VerticalGrowth.Down),
            Bounds = new GridRect(x, y, width, height),
            AnchorColumn = horizontal == AxisGrowth.Forward ? 0 : columns - 1,
            AnchorRow = growsUp ? contentRows - 1 : 0,
            InitialScrollRow = growsUp ? contentRows - visibleRows : 0,
        };
    }

    /// <summary>
    /// Auto: rows of up to five cells, balanced (15 cells → 5×3 like the reference sketch, 6 → 3×2).
    /// Fixed: the folder's own size; content can still grow past it and scroll.
    /// </summary>
    private static (int Columns, int MaxVisibleRows, int MinContentRows) PreferredShape(int cells, LayoutSpec spec)
    {
        if (spec.Mode == LayoutMode.Fixed)
        {
            int columns = Math.Clamp(spec.Columns, 1, LayoutSpec.MaxFixedColumns);
            int rows = Math.Clamp(spec.Rows, 1, LayoutSpec.MaxFixedRows);
            return (columns, rows, rows);
        }

        int rowsNeeded = DivideRoundingUp(cells, AutoMaxColumns);
        int autoColumns = DivideRoundingUp(cells, rowsNeeded);
        return (autoColumns, AutoMaxRows, 1);
    }

    private enum AxisGrowth
    {
        Forward,
        Backward,
    }

    /// <summary>
    /// Grows forward (right/down) when it fits, else backward (left/up); when neither fits, takes the larger side
    /// and shrinks to what fits there, never below one cell.
    /// </summary>
    private static (AxisGrowth Growth, int Count) ChooseAxis(int wanted, double spaceForward, double spaceBackward, double cellSize)
    {
        int fitForward = CellsThatFit(spaceForward, cellSize);
        if (wanted <= fitForward)
        {
            return (AxisGrowth.Forward, wanted);
        }

        int fitBackward = CellsThatFit(spaceBackward, cellSize);
        if (wanted <= fitBackward)
        {
            return (AxisGrowth.Backward, wanted);
        }

        return fitBackward > fitForward
            ? (AxisGrowth.Backward, Math.Max(1, fitBackward))
            : (AxisGrowth.Forward, Math.Max(1, fitForward));
    }

    private static int CellsThatFit(double space, double cellSize) =>
        space <= 0 ? 0 : (int)Math.Floor((space / cellSize) + FitTolerance);

    private static double ClampInto(double start, double size, double min, double max) =>
        size >= max - min ? min : Math.Clamp(start, min, max - size);

    private static int DivideRoundingUp(int value, int divisor) => (value + divisor - 1) / divisor;
}
