using ScreenCapHelper.Domain;

namespace ScreenCapHelper.Tests;

public sealed class SelectionGeometryTests
{
    private static readonly PhysicalBounds Monitor = new(100, 200, 800, 600);

    [Theory]
    [InlineData(120, 230, 220, 330)]
    [InlineData(220, 230, 120, 330)]
    [InlineData(120, 330, 220, 230)]
    [InlineData(220, 330, 120, 230)]
    public void NormalizesAllDragDirections(int startX, int startY, int endX, int endY)
    {
        bool created = SelectionGeometry.TryCreateMonitorLocalSelection(
            new SelectionPoint(startX, startY),
            new SelectionPoint(endX, endY),
            Monitor,
            out SelectionResult result);

        Assert.True(created);
        Assert.Equal(new SelectionResult(20, 30, 100, 100), result);
    }

    [Fact]
    public void UsesHalfOpenEndpointSemantics()
    {
        bool created = SelectionGeometry.TryCreateMonitorLocalSelection(
            new SelectionPoint(200, 300),
            new SelectionPoint(300, 400),
            Monitor,
            out SelectionResult result);

        Assert.True(created);
        Assert.Equal(100, result.Width);
        Assert.Equal(100, result.Height);
    }

    [Fact]
    public void AcceptsOneByOneSelection()
    {
        bool created = SelectionGeometry.TryCreateMonitorLocalSelection(
            new SelectionPoint(100, 200),
            new SelectionPoint(101, 201),
            Monitor,
            out SelectionResult result);

        Assert.True(created);
        Assert.Equal(new SelectionResult(0, 0, 1, 1), result);
    }

    [Theory]
    [InlineData(100, 200, 100, 300)]
    [InlineData(100, 200, 300, 200)]
    public void RejectsZeroAreaSelection(int startX, int startY, int endX, int endY)
    {
        bool created = SelectionGeometry.TryCreateMonitorLocalSelection(
            new SelectionPoint(startX, startY),
            new SelectionPoint(endX, endY),
            Monitor,
            out _);

        Assert.False(created);
    }

    [Theory]
    [InlineData(50, 300, 100, 300)]
    [InlineData(950, 300, 900, 300)]
    [InlineData(300, 150, 300, 200)]
    [InlineData(300, 850, 300, 800)]
    public void ClampsEndpointToEveryMonitorEdge(int pointX, int pointY, int expectedX, int expectedY)
    {
        SelectionPoint result = SelectionGeometry.ClampToBounds(new SelectionPoint(pointX, pointY), Monitor);

        Assert.Equal(new SelectionPoint(expectedX, expectedY), result);
    }

    [Theory]
    [InlineData(-1920, 0)]
    [InlineData(2560, -1440)]
    public void ConvertsVirtualCoordinatesToMonitorLocalCoordinates(int monitorX, int monitorY)
    {
        PhysicalBounds bounds = new(monitorX, monitorY, 1920, 1080);

        bool created = SelectionGeometry.TryCreateMonitorLocalSelection(
            new SelectionPoint(monitorX + 10, monitorY + 20),
            new SelectionPoint(monitorX + 110, monitorY + 220),
            bounds,
            out SelectionResult result);

        Assert.True(created);
        Assert.Equal(new SelectionResult(10, 20, 100, 200), result);
    }

    [Fact]
    public void AllowsSelectionToReachExclusiveRightAndBottomBounds()
    {
        bool created = SelectionGeometry.TryCreateMonitorLocalSelection(
            new SelectionPoint(100, 200),
            new SelectionPoint(1000, 1000),
            Monitor,
            out SelectionResult result);

        Assert.True(created);
        Assert.Equal(new SelectionResult(0, 0, 800, 600), result);
    }
}
