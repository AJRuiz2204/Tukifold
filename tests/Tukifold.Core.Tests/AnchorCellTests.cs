using Tukifold.Core.Layout;

namespace Tukifold.Core.Tests;

public sealed class AnchorCellTests
{
    [Fact]
    public void AroundPoint_CentersTheCellOnTheCursor()
    {
        Assert.Equal(new GridRect(452, 352, 96, 96), AnchorCell.AroundPoint(500, 400, 96, 96));
    }

    [Fact]
    public void AroundPoint_WorksLeftOfThePrimaryMonitor()
    {
        Assert.Equal(new GridRect(-1048, 10, 96, 80), AnchorCell.AroundPoint(-1000, 50, 96, 80));
    }

    [Theory]
    [InlineData(0, 96)]
    [InlineData(96, 0)]
    [InlineData(-1, 96)]
    public void AroundPoint_RejectsEmptySizes(double width, double height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AnchorCell.AroundPoint(0, 0, width, height));
    }

    [Theory]
    [InlineData(1.0, 96)]
    [InlineData(1.25, 120)]
    [InlineData(1.5, 144)]
    [InlineData(1.75, 168)]
    [InlineData(2.0, 192)]
    public void FallbackSize_Is96DipInPhysicalPixels(double scale, double expected)
    {
        Assert.Equal(expected, AnchorCell.FallbackSize(scale));
    }

    [Fact]
    public void Center_RoundsTowardsNegativeInfinity()
    {
        Assert.Equal((-952, 47), AnchorCell.Center(new GridRect(-1000, 10, 97, 75)));
    }
}
