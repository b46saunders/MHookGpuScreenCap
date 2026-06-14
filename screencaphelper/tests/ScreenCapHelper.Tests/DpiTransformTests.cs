using ScreenCapHelper.Domain;

namespace ScreenCapHelper.Tests;

public sealed class DpiTransformTests
{
    [Theory]
    [InlineData(96, 192, 192)]
    [InlineData(120, 240, 192)]
    [InlineData(144, 300, 200)]
    public void ConvertsPhysicalPixelsToDips(double dpi, double physical, double expectedDip)
    {
        DpiTransform transform = new(dpi, dpi);

        Assert.Equal(expectedDip, transform.PhysicalToDipX(physical), precision: 10);
        Assert.Equal(expectedDip, transform.PhysicalToDipY(physical), precision: 10);
    }

    [Fact]
    public void SupportsDifferentHorizontalAndVerticalDpi()
    {
        DpiTransform transform = new(120, 144);

        Assert.Equal(192, transform.PhysicalToDipX(240), precision: 10);
        Assert.Equal(192, transform.PhysicalToDipY(288), precision: 10);
        Assert.Equal(240, transform.DipToPhysicalX(192));
        Assert.Equal(288, transform.DipToPhysicalY(192));
    }

    [Fact]
    public void RoundsDipConversionAwayFromZeroAtMidpoints()
    {
        DpiTransform transform = new(120, 120);

        Assert.Equal(1, transform.DipToPhysicalX(0.4));
        Assert.Equal(-1, transform.DipToPhysicalY(-0.4));
    }
}
