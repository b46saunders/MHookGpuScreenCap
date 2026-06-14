using MHookGpuScreenCap.Contracts;
using MHookGpuScreenCap.Testing.Capture;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class DesktopOcclusionInspectorTests
{
    [Fact]
    public void Intersects_RequiresPositiveAreaOverlap()
    {
        var target = new PixelRectangle(0, 0, 100, 100);
        Assert.True(DesktopOcclusionInspector.Intersects(target, new PixelRectangle(99, 99, 10, 10)));
        Assert.False(DesktopOcclusionInspector.Intersects(target, new PixelRectangle(100, 0, 10, 10)));
    }
}
