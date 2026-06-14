using MHookGpuScreenCap.Contracts;
using MHookGpuScreenCap.Testing.Capture;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class PixelCoordinatesTests
{
    [Fact]
    public void Translate_OffsetsRelativeRectangle()
    {
        var result = PixelCoordinates.Translate(new PixelRectangle(100, 200, 640, 480), new PixelRectangle(10, 20, 30, 40));
        Assert.Equal(new PixelRectangle(110, 220, 30, 40), result);
    }

    [Fact]
    public void Contains_RequiresCompleteContainment()
    {
        var outer = new PixelRectangle(100, 200, 640, 480);
        Assert.True(PixelCoordinates.Contains(outer, new PixelRectangle(100, 200, 640, 480)));
        Assert.False(PixelCoordinates.Contains(outer, new PixelRectangle(99, 200, 1, 1)));
    }
}
