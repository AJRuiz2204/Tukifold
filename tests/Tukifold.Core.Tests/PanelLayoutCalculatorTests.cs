using Tukifold.Core.Layout;
using Tukifold.Core.Models;

namespace Tukifold.Core.Tests;

public sealed class PanelLayoutCalculatorTests
{
    private const double Cell = 100;

    /// <remarks>1920x1040 work area (1080p minus a 40 px taskbar) made of 100x100 cells.</remarks>
    private static readonly GridRect WorkArea = new(0, 0, 1920, 1040);
    private static readonly LayoutSpec Auto = LayoutSpec.Default;

    private static GridRect CellAt(double x, double y) => new(x, y, Cell, Cell);

    [Fact]
    public void TopLeftCorner_GrowsRightAndDown_WithAnchorAtTopLeft()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 0), WorkArea, itemCount: 14, Auto);

        Assert.Equal(new GrowDirection(HorizontalGrowth.Right, VerticalGrowth.Down), layout.Direction);
        Assert.Equal(5, layout.Columns);
        Assert.Equal(3, layout.VisibleRows);
        Assert.Equal(new GridRect(0, 0, 500, 300), layout.Bounds);
        Assert.Equal((0, 0), (layout.AnchorColumn, layout.AnchorRow));
        Assert.False(layout.IsScrollable);
    }

    [Fact]
    public void TopRightCorner_GrowsLeft_WithAnchorInLastColumn()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(1800, 0), WorkArea, itemCount: 14, Auto);

        Assert.Equal(new GrowDirection(HorizontalGrowth.Left, VerticalGrowth.Down), layout.Direction);
        Assert.Equal(new GridRect(1400, 0, 500, 300), layout.Bounds);
        Assert.Equal((4, 0), (layout.AnchorColumn, layout.AnchorRow));
    }

    [Fact]
    public void BottomLeftCorner_GrowsUp_WithAnchorInLastRow()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 900), WorkArea, itemCount: 14, Auto);

        Assert.Equal(new GrowDirection(HorizontalGrowth.Right, VerticalGrowth.Up), layout.Direction);
        Assert.Equal(new GridRect(0, 700, 500, 300), layout.Bounds);
        Assert.Equal((0, 2), (layout.AnchorColumn, layout.AnchorRow));
        Assert.Equal(0, layout.InitialScrollRow);
    }

    [Fact]
    public void BottomRightCorner_GrowsLeftAndUp()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(1800, 900), WorkArea, itemCount: 14, Auto);

        Assert.Equal(new GrowDirection(HorizontalGrowth.Left, VerticalGrowth.Up), layout.Direction);
        Assert.Equal(new GridRect(1400, 700, 500, 300), layout.Bounds);
        Assert.Equal((4, 2), (layout.AnchorColumn, layout.AnchorRow));
    }

    [Fact]
    public void PanelStaysInsideWorkArea_ForEveryCellOnTheGrid()
    {
        for (double x = 0.0; x + Cell <= WorkArea.Width; x += Cell)
        {
            for (double y = 0.0; y + Cell <= WorkArea.Height; y += Cell)
            {
                PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(x, y), WorkArea, itemCount: 30, Auto);

                Assert.True(layout.Bounds.X >= WorkArea.X && layout.Bounds.Right <= WorkArea.Right, $"x out of work area at ({x},{y})");
                Assert.True(layout.Bounds.Y >= WorkArea.Y && layout.Bounds.Bottom <= WorkArea.Bottom, $"y out of work area at ({x},{y})");
                Assert.True(ContainsCell(layout.Bounds, CellAt(x, y)), $"panel does not cover the folder cell at ({x},{y})");
            }
        }
    }

    [Fact]
    public void RightEdgeWithRoomOnlyForThreeColumnsOnTheRight_GrowsLeftInstead()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(1600, 0), WorkArea, itemCount: 14, Auto);

        Assert.Equal(HorizontalGrowth.Left, layout.Direction.Horizontal);
        Assert.Equal(5, layout.Columns);
        Assert.Equal(1700, layout.Bounds.Right);
    }

    [Fact]
    public void SmallMonitor_ShrinksColumnsAndRows_AndScrolls()
    {
        GridRect small = new(0, 0, 300, 200);

        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 0), small, itemCount: 14, Auto);

        Assert.Equal(3, layout.Columns);
        Assert.Equal(2, layout.VisibleRows);
        Assert.Equal(5, layout.ContentRows);
        Assert.True(layout.IsScrollable);
        Assert.Equal(new GridRect(0, 0, 300, 200), layout.Bounds);
    }

    [Fact]
    public void TooTallForBothSides_PicksLargerSide_AndScrolls()
    {
        GridRect shortArea = new(0, 0, 1920, 500);

        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 300), shortArea, itemCount: 19, Auto);

        Assert.Equal(VerticalGrowth.Up, layout.Direction.Vertical);
        Assert.Equal(4, layout.VisibleRows);
        Assert.Equal(new GridRect(0, 0, 500, 400), layout.Bounds);
        Assert.False(layout.IsScrollable);
    }

    [Fact]
    public void GrowingUpWithScroll_StartsScrolledToTheAnchorRow()
    {
        GridRect shortArea = new(0, 0, 1920, 300);

        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 200), shortArea, itemCount: 19, Auto);

        Assert.Equal(VerticalGrowth.Up, layout.Direction.Vertical);
        Assert.Equal(3, layout.VisibleRows);
        Assert.Equal(4, layout.ContentRows);
        Assert.Equal(3, layout.AnchorRow);
        Assert.Equal(1, layout.InitialScrollRow);
    }

    [Fact]
    public void NegativeCoordinates_MonitorLeftOfPrimary_Work()
    {
        GridRect leftMonitor = new(-1920, 0, 1920, 1040);

        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(-100, 0), leftMonitor, itemCount: 14, Auto);

        Assert.Equal(HorizontalGrowth.Left, layout.Direction.Horizontal);
        Assert.Equal(new GridRect(-500, 0, 500, 300), layout.Bounds);
    }

    /// <remarks>Icon half under the taskbar.</remarks>
    [Fact]
    public void FolderCellPartlyOutsideWorkArea_PanelIsClampedInside()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 990), WorkArea, itemCount: 4, Auto);

        Assert.True(layout.Bounds.Bottom <= WorkArea.Bottom);
    }

    [Fact]
    public void FractionalDipSpace_StillFitsWholeCells()
    {
        GridRect cell = new(0, 0, 100 / 1.5, 100 / 1.5);
        GridRect area = new(0, 0, 5 * (100 / 1.5), 3 * (100 / 1.5));

        PanelLayout layout = PanelLayoutCalculator.Calculate(cell, area, itemCount: 14, Auto);

        Assert.Equal(5, layout.Columns);
        Assert.Equal(3, layout.VisibleRows);
        Assert.Equal(HorizontalGrowth.Right, layout.Direction.Horizontal);
    }

    [Theory]
    [InlineData(0, 2, 1)]
    [InlineData(1, 2, 1)]
    [InlineData(3, 4, 1)]
    [InlineData(4, 5, 1)]
    [InlineData(5, 3, 2)]
    [InlineData(7, 4, 2)]
    [InlineData(14, 5, 3)]
    [InlineData(19, 5, 4)]
    public void Auto_ShapeFollowsItemCount(int items, int expectedColumns, int expectedRows)
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 0), WorkArea, items, Auto);

        Assert.Equal(expectedColumns, layout.Columns);
        Assert.Equal(expectedRows, layout.VisibleRows);
        Assert.True(layout.ItemCapacity >= items);
    }

    [Fact]
    public void Auto_MoreThanFiveByFour_ScrollsAtFourRows()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 0), WorkArea, itemCount: 30, Auto);

        Assert.Equal(5, layout.Columns);
        Assert.Equal(4, layout.VisibleRows);
        Assert.Equal(7, layout.ContentRows);
        Assert.True(layout.IsScrollable);
    }

    [Fact]
    public void Fixed_KeepsItsSizeEvenWithFewItems()
    {
        LayoutSpec spec = new() { Mode = LayoutMode.Fixed, Columns = 4, Rows = 3 };

        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 0), WorkArea, itemCount: 2, spec);

        Assert.Equal(4, layout.Columns);
        Assert.Equal(3, layout.VisibleRows);
        Assert.Equal(3, layout.ContentRows);
    }

    [Fact]
    public void Fixed_OverflowScrolls()
    {
        LayoutSpec spec = new() { Mode = LayoutMode.Fixed, Columns = 2, Rows = 2 };

        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 0), WorkArea, itemCount: 9, spec);

        Assert.Equal(2, layout.VisibleRows);
        Assert.Equal(5, layout.ContentRows);
        Assert.True(layout.IsScrollable);
    }

    [Fact]
    public void ItemCells_SkipTheAnchor_AndCoverEveryOtherCell()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(1800, 900), WorkArea, itemCount: 14, Auto);

        List<(int Column, int Row)> cells = Enumerable.Range(0, layout.ItemCapacity).Select(layout.GetItemCell).ToList();

        Assert.DoesNotContain((layout.AnchorColumn, layout.AnchorRow), cells);
        Assert.Equal(cells.Count, cells.Distinct().Count());
        Assert.Equal((0, 0), cells[0]);
        Assert.Equal(layout.Columns * layout.ContentRows - 1, cells.Count);
    }

    [Fact]
    public void ItemCell_OutOfRange_Throws()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(CellAt(0, 0), WorkArea, itemCount: 3, Auto);

        Assert.Throws<ArgumentOutOfRangeException>(() => layout.GetItemCell(layout.ItemCapacity));
        Assert.Throws<ArgumentOutOfRangeException>(() => layout.GetItemCell(-1));
    }

    [Fact]
    public void InvalidInput_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PanelLayoutCalculator.Calculate(new GridRect(0, 0, 0, 100), WorkArea, 1, Auto));
        Assert.Throws<ArgumentOutOfRangeException>(() => PanelLayoutCalculator.Calculate(CellAt(0, 0), new GridRect(0, 0, 100, 0), 1, Auto));
        Assert.Throws<ArgumentOutOfRangeException>(() => PanelLayoutCalculator.Calculate(CellAt(0, 0), WorkArea, -1, Auto));
    }

    private static bool ContainsCell(GridRect bounds, GridRect cell) =>
        cell.X >= bounds.X && cell.Right <= bounds.Right && cell.Y >= bounds.Y && cell.Bottom <= bounds.Bottom;
}
