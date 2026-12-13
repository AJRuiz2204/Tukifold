using Tukifold.Core.Layout;
using Tukifold.Core.Models;

namespace Tukifold.Core.Tests;

public sealed class PanelGeometryTests
{
    /// <remarks>A 5x3 panel of 76x106 physical cells, as the desktop reports them at 100 %, scaled to the monitor.</remarks>
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2.0)]
    public void CellsTileTheWindowExactly_AtEverySupportedScale(double scale)
    {
        GridRect cell = new(0, 0, Math.Round(76 * scale), Math.Round(106 * scale));
        PanelLayout layout = PanelLayoutCalculator.Calculate(cell, new GridRect(0, 0, 3840, 2100), itemCount: 14, LayoutSpec.Default);

        PanelGeometry geometry = PanelGeometry.FromPhysical(layout, scale);

        Assert.Equal(layout.Bounds.Width / scale, geometry.Width, precision: 9);
        Assert.Equal(layout.Bounds.Height / scale, geometry.Height, precision: 9);
        Assert.Equal(geometry.Width, geometry.CellWidth * layout.Columns, precision: 9);
        Assert.Equal(geometry.Height, geometry.CellHeight * layout.VisibleRows, precision: 9);
        Assert.Equal(cell.Width / scale, geometry.CellWidth, precision: 9);
    }

    [Fact]
    public void At150Percent_DividesPhysicalPixelsByOnePointFive()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(new GridRect(0, 0, 150, 120), new GridRect(0, 0, 2880, 1560), itemCount: 5, LayoutSpec.Default);

        PanelGeometry geometry = PanelGeometry.FromPhysical(layout, 1.5);

        Assert.Equal((3, 2), (layout.Columns, layout.VisibleRows));
        Assert.Equal(300, geometry.Width, precision: 9);
        Assert.Equal(160, geometry.Height, precision: 9);
        Assert.Equal(100, geometry.CellWidth, precision: 9);
        Assert.Equal(80, geometry.CellHeight, precision: 9);
    }

    /// <remarks>Folder near the bottom of a short monitor: grows up, 3 of 4 rows visible, anchor in the last row.</remarks>
    [Fact]
    public void ScrollablePanel_ContentIsTallerThanViewport_AndStartsAtTheAnchorRow()
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(new GridRect(0, 400, 200, 200), new GridRect(0, 0, 3840, 600), itemCount: 19, LayoutSpec.Default);

        PanelGeometry geometry = PanelGeometry.FromPhysical(layout, 2.0);

        Assert.True(layout.IsScrollable);
        Assert.Equal(100, geometry.CellHeight, precision: 9);
        Assert.Equal(300, geometry.Height, precision: 9);
        Assert.Equal(400, geometry.ContentHeight, precision: 9);
        Assert.Equal(100, geometry.InitialScrollOffset, precision: 9);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidScale_Throws(double scale)
    {
        PanelLayout layout = PanelLayoutCalculator.Calculate(new GridRect(0, 0, 100, 100), new GridRect(0, 0, 1920, 1040), itemCount: 3, LayoutSpec.Default);

        Assert.Throws<ArgumentOutOfRangeException>(() => PanelGeometry.FromPhysical(layout, scale));
    }

    [Fact]
    public void DpiScaling_KeepsNegativeCoordinates()
    {
        GridRect dip = DpiScaling.ToDip(new GridRect(-1500, -300, 150, 75), 1.5);

        Assert.Equal(new GridRect(-1000, -200, 100, 50), dip);
    }
}
