using Tukifold.Core.Layout;

namespace Tukifold.Core.Tests;

public sealed class PanelOpeningTests
{
    [Theory]
    [InlineData(HorizontalGrowth.Right, VerticalGrowth.Down, 0, 0, 0.0, 0.0)]
    [InlineData(HorizontalGrowth.Left, VerticalGrowth.Down, 3, 0, 1.0, 0.0)]
    [InlineData(HorizontalGrowth.Right, VerticalGrowth.Up, 0, 2, 0.0, 1.0)]
    [InlineData(HorizontalGrowth.Left, VerticalGrowth.Up, 3, 2, 1.0, 1.0)]
    public void Origin_IsTheCornerTheFolderCellSitsIn(
        HorizontalGrowth horizontal,
        VerticalGrowth vertical,
        int anchorColumn,
        int anchorRow,
        double expectedX,
        double expectedY)
    {
        PanelLayout layout = Layout(new GrowDirection(horizontal, vertical), columns: 4, visibleRows: 3, contentRows: 3, anchorColumn, anchorRow, scrollRow: 0);

        Assert.Equal((expectedX, expectedY), PanelOpening.Origin(layout));
    }

    /// <remarks>
    /// Growing up with 6 content rows and 3 visible: the panel opens scrolled to the bottom, where the anchor is.
    /// </remarks>
    [Fact]
    public void Origin_FollowsTheScrolledAnchor()
    {
        PanelLayout layout = Layout(new GrowDirection(HorizontalGrowth.Right, VerticalGrowth.Up), columns: 4, visibleRows: 3, contentRows: 6, anchorColumn: 0, anchorRow: 5, scrollRow: 3);

        Assert.Equal((0.0, 1.0), PanelOpening.Origin(layout));
    }

    [Fact]
    public void Origin_IsClampedWhenTheAnchorIsOutOfView()
    {
        PanelLayout layout = Layout(new GrowDirection(HorizontalGrowth.Right, VerticalGrowth.Up), columns: 4, visibleRows: 3, contentRows: 6, anchorColumn: 0, anchorRow: 5, scrollRow: 0);

        Assert.Equal((0.0, 1.0), PanelOpening.Origin(layout));
    }

    [Fact]
    public void Duration_IsWithinTheFluentRange()
    {
        Assert.InRange(PanelOpening.Duration.TotalMilliseconds, 120, 160);
        Assert.InRange(PanelOpening.InitialScale, 0.5, 0.99);
    }

    private static PanelLayout Layout(GrowDirection direction, int columns, int visibleRows, int contentRows, int anchorColumn, int anchorRow, int scrollRow) => new()
    {
        Columns = columns,
        VisibleRows = visibleRows,
        ContentRows = contentRows,
        Direction = direction,
        Bounds = new GridRect(0, 0, columns * 100, visibleRows * 125),
        AnchorColumn = anchorColumn,
        AnchorRow = anchorRow,
        InitialScrollRow = scrollRow,
    };
}
