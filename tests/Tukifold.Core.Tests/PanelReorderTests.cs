using Tukifold.Core.Layout;

namespace Tukifold.Core.Tests;

public sealed class PanelReorderTests
{
    /// <remarks>
    /// 3 columns x 2 rows, anchor at (0,0) as when growing right/down:
    /// [F] [0] [1]
    /// [2] [3] [4]
    /// </remarks>
    private static readonly PanelLayout TopLeftAnchor = Layout(columns: 3, rows: 2, anchorColumn: 0, anchorRow: 0);

    /// <remarks>
    /// Anchor at the bottom-right corner, as when growing left/up:
    /// [0] [1] [2]
    /// [3] [4] [F]
    /// </remarks>
    private static readonly PanelLayout BottomRightAnchor = Layout(columns: 3, rows: 2, anchorColumn: 2, anchorRow: 1);

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(0, 1, 2)]
    [InlineData(2, 1, 4)]
    public void TargetIndex_SkipsAnAnchorBeforeTheCell(int column, int row, int expected)
    {
        Assert.Equal(expected, PanelReorder.TargetIndex(TopLeftAnchor, column, row, itemCount: 5));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(2, 0, 2)]
    [InlineData(1, 1, 4)]
    public void TargetIndex_IgnoresAnAnchorAfterTheCell(int column, int row, int expected)
    {
        Assert.Equal(expected, PanelReorder.TargetIndex(BottomRightAnchor, column, row, itemCount: 5));
    }

    [Fact]
    public void TargetIndex_AgreesWithGetItemCell()
    {
        foreach (PanelLayout? layout in new[] { TopLeftAnchor, BottomRightAnchor })
        {
            for (int i = 0; i < layout.ItemCapacity; i++)
            {
                (int column, int row) = layout.GetItemCell(i);
                Assert.Equal(i, PanelReorder.TargetIndex(layout, column, row, layout.ItemCapacity));
            }
        }
    }

    [Fact]
    public void TargetIndex_IsNullOnTheAnchorAndOutsideTheGrid()
    {
        Assert.Null(PanelReorder.TargetIndex(TopLeftAnchor, 0, 0, 5));
        Assert.Null(PanelReorder.TargetIndex(BottomRightAnchor, 2, 1, 5));
        Assert.Null(PanelReorder.TargetIndex(TopLeftAnchor, 3, 0, 5));
        Assert.Null(PanelReorder.TargetIndex(TopLeftAnchor, 0, 2, 5));
        Assert.Null(PanelReorder.TargetIndex(TopLeftAnchor, -1, 0, 5));
        Assert.Null(PanelReorder.TargetIndex(TopLeftAnchor, 1, 0, 0));
    }

    /// <remarks>Two apps occupy (1,0) and (2,0); (2,1) is empty.</remarks>
    [Fact]
    public void TargetIndex_AnEmptyCellAfterTheLastAppMeansTheEnd()
    {
        Assert.Equal(1, PanelReorder.TargetIndex(TopLeftAnchor, 2, 1, itemCount: 2));
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(99.9, 0, 0, 0)]
    [InlineData(100, 0, 1, 0)]
    [InlineData(299, 249, 2, 1)]
    public void CellAt_DividesByTheCellSize(double x, double y, int column, int row)
    {
        Assert.Equal((column, row), PanelReorder.CellAt(TopLeftAnchor, x, y, 100, 125));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -0.5)]
    [InlineData(300, 0)]
    [InlineData(0, 250)]
    [InlineData(double.NaN, 0)]
    public void CellAt_IsNullOutsideTheGrid(double x, double y)
    {
        Assert.Null(PanelReorder.CellAt(TopLeftAnchor, x, y, 100, 125));
    }

    [Fact]
    public void CellAt_IsNullWithoutACellSize()
    {
        Assert.Null(PanelReorder.CellAt(TopLeftAnchor, 10, 10, 0, 125));
    }

    [Theory]
    [InlineData(0, 2, "bcad")]
    [InlineData(3, 0, "dabc")]
    [InlineData(1, 1, "abcd")]
    [InlineData(2, 3, "abdc")]
    public void Move_TakesTheItemOutAndInsertsItAtTheTarget(int from, int to, string expected)
    {
        IReadOnlyList<char> moved = PanelReorder.Move("abcd".ToCharArray(), from, to);

        Assert.Equal(expected, new string(moved.ToArray()));
    }

    [Fact]
    public void Move_DoesNotChangeTheSource()
    {
        char[] source = "abcd".ToCharArray();
        _ = PanelReorder.Move(source, 0, 3);

        Assert.Equal("abcd", new string(source));
    }

    [Fact]
    public void Move_RejectsIndexesOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PanelReorder.Move("ab".ToCharArray(), 2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PanelReorder.Move("ab".ToCharArray(), 0, 2));
    }

    private static PanelLayout Layout(int columns, int rows, int anchorColumn, int anchorRow) => new()
    {
        Columns = columns,
        VisibleRows = rows,
        ContentRows = rows,
        Direction = new GrowDirection(HorizontalGrowth.Right, VerticalGrowth.Down),
        Bounds = new GridRect(0, 0, columns * 100, rows * 125),
        AnchorColumn = anchorColumn,
        AnchorRow = anchorRow,
        InitialScrollRow = 0,
    };
}
