using ScreenCapHelper.DesktopTests.Infrastructure;

namespace ScreenCapHelper.DesktopTests;

public sealed class CaptureWorkflowTests(DesktopTestEnvironment environment) : DesktopTestBase(environment)
{
    public static TheoryData<int, int, int, int> Directions => new()
    {
        { 100, 100, 180, 160 },
        { 180, 100, 100, 160 },
        { 100, 160, 180, 100 },
        { 180, 160, 100, 100 },
    };

    public static TheoryData<string> Edges => ["left", "top", "right", "bottom"];

    [Theory]
    [MemberData(nameof(Directions))]
    public async Task DragInEveryDirectionCopiesExactMonitorLocalJson(int startX, int startY, int endX, int endY)
    {
        MonitorInfo monitor = Environment.PrimaryMonitor;
        using ClipboardScope clipboard = new($"desktop-direction-{Guid.NewGuid():N}");
        (ScreenCapHelperProcess process, _) = await LaunchOnAsync(monitor);
        await using (process)
        {
            AssertNoConsoleOrDialog(process);
            NativeInput.Drag(DesktopTestEnvironment.Inset(monitor, startX, startY), DesktopTestEnvironment.Inset(monitor, endX, endY));
            await process.WaitForNoOverlayAsync();
            Assert.False(process.HasExited);
            Assert.Equal(Json(Math.Min(startX, endX), Math.Min(startY, endY), Math.Abs(endX - startX), Math.Abs(endY - startY)), ClipboardScope.GetText());
            Assert.Equal(0, await process.ExitThroughTrayAsync());
        }

        Environment.AssertClean();
    }

    [Fact]
    public async Task ExactOnePixelSelectionIsAccepted()
    {
        MonitorInfo monitor = Environment.PrimaryMonitor;
        using ClipboardScope clipboard = new($"desktop-one-pixel-{Guid.NewGuid():N}");
        (ScreenCapHelperProcess process, _) = await LaunchOnAsync(monitor);
        await using (process)
        {
            NativeInput.Drag(DesktopTestEnvironment.Inset(monitor, 100, 100), DesktopTestEnvironment.Inset(monitor, 101, 101));
            await process.WaitForNoOverlayAsync();
            Assert.Equal(Json(100, 100, 1, 1), ClipboardScope.GetText());
            Assert.Equal(0, await process.ExitThroughTrayAsync());
        }
    }

    [Theory]
    [MemberData(nameof(Edges))]
    public async Task DragBeyondMonitorEdgeIsClamped(string edge)
    {
        MonitorInfo monitor = edge is "right" or "bottom"
            ? Environment.Monitors.OrderBy(candidate => candidate.Bounds.Left).First()
            : Environment.PrimaryMonitor;
        using ClipboardScope clipboard = new($"desktop-edge-{edge}-{Guid.NewGuid():N}");
        NativePoint start;
        NativePoint end;
        string expected;
        switch (edge)
        {
            case "left":
                start = DesktopTestEnvironment.Inset(monitor, 100, 120);
                end = new NativePoint(monitor.Bounds.Left - 100, start.Y + 40);
                expected = Json(0, 120, 100, 40);
                break;
            case "top":
                start = DesktopTestEnvironment.Inset(monitor, 120, 100);
                end = new NativePoint(start.X + 40, monitor.Bounds.Top - 100);
                expected = Json(120, 0, 40, 100);
                break;
            case "right":
                start = DesktopTestEnvironment.Inset(monitor, monitor.Bounds.Width - 100, 120);
                end = new NativePoint(monitor.Bounds.Right + 100, start.Y + 40);
                expected = Json(monitor.Bounds.Width - 100, 120, 100, 40);
                break;
            case "bottom":
                start = DesktopTestEnvironment.Inset(monitor, monitor.Bounds.Width - 100, monitor.Bounds.Height - 100);
                end = new NativePoint(monitor.Bounds.Right + 100, monitor.Bounds.Bottom + 100);
                expected = Json(monitor.Bounds.Width - 100, monitor.Bounds.Height - 100, 100, 100);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(edge));
        }

        (ScreenCapHelperProcess process, _) = await LaunchOnAsync(monitor);
        await using (process)
        {
            NativeInput.Drag(start, end);
            await process.WaitForNoOverlayAsync();
            Assert.Equal(expected, ClipboardScope.GetText());
            Assert.Equal(0, await process.ExitThroughTrayAsync());
        }
    }

    [Fact]
    public async Task EveryAttachedMonitorUsesLocalCoordinatesAndPhysicalPixels()
    {
        foreach (MonitorInfo monitor in Environment.Monitors)
        {
            using ClipboardScope clipboard = new($"desktop-monitor-{Guid.NewGuid():N}");
            (ScreenCapHelperProcess process, WindowInfo overlay) = await LaunchOnAsync(monitor);
            await using (process)
            {
                Assert.Equal(monitor.Bounds, overlay.Bounds);
                NativePoint start = DesktopTestEnvironment.Inset(monitor, 80, 70);
                NativePoint end = DesktopTestEnvironment.Inset(monitor, 140, 110);
                NativeWindows.SetCursorPosition(start.X, start.Y);
                Assert.Equal(start, NativeWindows.GetCursorPosition());
                NativeInput.Drag(start, end);
                await process.WaitForNoOverlayAsync();
                Assert.Equal(Json(80, 70, 60, 40), ClipboardScope.GetText());
                Assert.Equal(0, await process.ExitThroughTrayAsync());
            }
        }
    }
}
