using Tukifold.Core.Layout;

namespace Tukifold.Core.Tests;

public sealed class PanelNavigationTests
{
    private const int F = PanelNavigation.Anchor;

    /// <remarks>
    /// Grows right/down, anchor top-left, 5 apps:
    /// [F] [0] [1]
    /// [2] [3] [4]
    /// </remarks>
    private static readonly PanelLayout TopLeft = Layout(columns: 3, rows: 2, anchorColumn: 0, anchorRow: 0);

    /// <remarks>
    /// Grows left/up, anchor bottom-right, 3 apps leave a gap before it:
    /// [0] [1] [2]
    /// [ ] [ ] [F]
    /// </remarks>
    private static readonly PanelLayout BottomRight = Layout(columns: 3, rows: 2, anchorColumn: 2, anchorRow: 1);

    /// <remarks>
    /// <para><c>[InlineData(1, 2)]</c>: wraps to the next row in reading order</para>
    /// <para><c>[InlineData(4, 4)]</c>: last cell: stays</para>
    /// </remarks>
    [Theory]
    [InlineData(F, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 4)]
    public void Right_FollowsReadingOrder(int from, int expected)
    {
        Assert.Equal(expected, PanelNavigation.Move(TopLeft, 5, from, PanelNavigationKey.Right));
    }

    /// <remarks>
    /// <para><c>[InlineData(0, F)]</c>: onto the folder cell</para>
    /// <para><c>[InlineData(F, F)]</c>: first cell: stays</para>
    /// </remarks>
    [Theory]
    [InlineData(0, F)]
    [InlineData(2, 1)]
    [InlineData(F, F)]
    public void Left_FollowsReadingOrder(int from, int expected)
    {
        Assert.Equal(expected, PanelNavigation.Move(TopLeft, 5, from, PanelNavigationKey.Left));
    }

    /// <remarks><c>[InlineData(3, 3)]</c>: last row: stays</remarks>
    [Theory]
    [InlineData(F, 2)]
    [InlineData(0, 3)]
    [InlineData(1, 4)]
    [InlineData(3, 3)]
    public void Down_KeepsTheColumn(int from, int expected)
    {
        Assert.Equal(expected, PanelNavigation.Move(TopLeft, 5, from, PanelNavigationKey.Down));
    }

    [Theory]
    [InlineData(2, F)]
    [InlineData(4, 1)]
    [InlineData(0, 0)]
    public void Up_KeepsTheColumn(int from, int expected)
    {
        Assert.Equal(expected, PanelNavigation.Move(TopLeft, 5, from, PanelNavigationKey.Up));
    }

    /// <remarks>From app 1 (column 1), the cell below is empty; the anchor at column 2 is the only one in that row.</remarks>
    [Fact]
    public void Down_FallsBackToTheNearestOccupiedCellOfTheNextRow()
    {
        Assert.Equal(F, PanelNavigation.Move(BottomRight, 3, 1, PanelNavigationKey.Down));
        Assert.Equal(F, PanelNavigation.Move(BottomRight, 3, 0, PanelNavigationKey.Down));
    }

    [Fact]
    public void Right_SkipsEmptyCellsUpToTheAnchor()
    {
        Assert.Equal(F, PanelNavigation.Move(BottomRight, 3, 2, PanelNavigationKey.Right));
        Assert.Equal(2, PanelNavigation.Move(BottomRight, 3, F, PanelNavigationKey.Left));
    }

    /// <remarks>
    /// 2 columns x 4 rows, anchor bottom-left, one app:
    /// [0] [ ]
    /// [ ] [ ]
    /// [ ] [ ]
    /// [F] [ ]
    /// </remarks>
    [Fact]
    public void Down_SkipsEmptyRows()
    {
        PanelLayout tall = Layout(columns: 2, rows: 4, anchorColumn: 0, anchorRow: 3);

        Assert.Equal(F, PanelNavigation.Move(tall, 1, 0, PanelNavigationKey.Down));
        Assert.Equal(0, PanelNavigation.Move(tall, 1, F, PanelNavigationKey.Up));
    }

    [Fact]
    public void HomeAndEnd_GoToTheFirstAndLastApp()
    {
        Assert.Equal(0, PanelNavigation.Move(TopLeft, 5, 3, PanelNavigationKey.Home));
        Assert.Equal(4, PanelNavigation.Move(TopLeft, 5, F, PanelNavigationKey.End));
        Assert.Equal(F, PanelNavigation.Move(TopLeft, 0, F, PanelNavigationKey.Home));
        Assert.Equal(F, PanelNavigation.Move(TopLeft, 0, F, PanelNavigationKey.End));
    }

    [Fact]
    public void EmptyPanel_StaysOnTheAnchor()
    {
        foreach (PanelNavigationKey key in Enum.GetValues<PanelNavigationKey>())
        {
            Assert.Equal(F, PanelNavigation.Move(TopLeft, 0, F, key));
        }
    }

    /// <remarks>
    /// <para>2 columns, 2 visible rows of 5 content rows, anchor top-left, 7 apps:
    /// [F] [0]
    /// [1] [2]   &lt;- visible page ends here
    /// [3] [4]
    /// [5] [6]
    /// [ ] [ ]</para>
    /// <para>row 4 is empty: back to row 3</para>
    /// </remarks>
    [Fact]
    public void PageDown_JumpsOneVisiblePageAndClampsToTheContent()
    {
        PanelLayout scrolling = Layout(columns: 2, rows: 5, anchorColumn: 0, anchorRow: 0, visibleRows: 2);

        Assert.Equal(4, PanelNavigation.Move(scrolling, 7, 0, PanelNavigationKey.PageDown));
        Assert.Equal(5, PanelNavigation.Move(scrolling, 7, 3, PanelNavigationKey.PageDown));
        Assert.Equal(6, PanelNavigation.Move(scrolling, 7, 4, PanelNavigationKey.PageDown));
        Assert.Equal(1, PanelNavigation.Move(scrolling, 7, 5, PanelNavigationKey.PageUp));
        Assert.Equal(F, PanelNavigation.Move(scrolling, 7, 1, PanelNavigationKey.PageUp));
    }

    [Fact]
    public void StalePosition_RestartsAtTheFirstApp()
    {
        Assert.Equal(0, PanelNavigation.Move(TopLeft, 2, 4, PanelNavigationKey.Right));
        Assert.Equal(F, PanelNavigation.Move(TopLeft, 0, 4, PanelNavigationKey.Right));
    }

    /// <remarks>Back to the first cell in reading order, then walk to the end.</remarks>
    [Fact]
    public void EveryOccupiedCellIsReachableWithRight()
    {
        foreach ((PanelLayout? layout, int count) in new[] { (TopLeft, 5), (BottomRight, 3), (BottomRight, 5) })
        {
            HashSet<int> seen = new();
            int position = PanelNavigation.Move(layout, count, F, PanelNavigationKey.Home);

            for (int i = 0; i < count + 1; i++)
            {
                position = PanelNavigation.Move(layout, count, position, PanelNavigationKey.Left);
            }

            for (int i = 0; i < count + 1; i++)
            {
                seen.Add(position);
                position = PanelNavigation.Move(layout, count, position, PanelNavigationKey.Right);
            }

            Assert.Equal(count + 1, seen.Count);
            Assert.Contains(F, seen);
        }
    }

    [Theory]
    [InlineData(1, 7, 0)]
    [InlineData(7, 7, 6)]
    [InlineData(9, 12, 8)]
    public void ItemForDigit_IsTheItemsOrder(int digit, int count, int expected)
    {
        Assert.Equal(expected, PanelNavigation.ItemForDigit(digit, count));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(6, 5)]
    [InlineData(10, 20)]
    [InlineData(1, 0)]
    public void ItemForDigit_IsNullWithoutThatApp(int digit, int count)
    {
        Assert.Null(PanelNavigation.ItemForDigit(digit, count));
    }

    [Fact]
    public void PositionAt_IsTheInverseOfCellOf()
    {
        foreach (PanelLayout? layout in new[] { TopLeft, BottomRight })
        {
            for (int position = F; position < layout.ItemCapacity; position++)
            {
                (int column, int row) = PanelNavigation.CellOf(layout, position);
                Assert.Equal(position, PanelNavigation.PositionAt(layout, layout.ItemCapacity, column, row));
            }
        }

        Assert.Null(PanelNavigation.PositionAt(BottomRight, 3, 0, 1));
        Assert.Null(PanelNavigation.PositionAt(TopLeft, 5, 3, 0));
        Assert.Null(PanelNavigation.PositionAt(TopLeft, 5, 0, -1));
    }

    private static PanelLayout Layout(int columns, int rows, int anchorColumn, int anchorRow, int? visibleRows = null) => new()
    {
        Columns = columns,
        VisibleRows = visibleRows ?? rows,
        ContentRows = rows,
        Direction = new GrowDirection(HorizontalGrowth.Right, VerticalGrowth.Down),
        Bounds = new GridRect(0, 0, columns * 100, (visibleRows ?? rows) * 125),
        AnchorColumn = anchorColumn,
        AnchorRow = anchorRow,
        InitialScrollRow = 0,
    };
}
