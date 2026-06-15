using ScreenCapHelper.DesktopTests.Infrastructure;

namespace ScreenCapHelper.DesktopTests;

public sealed class CancellationWorkflowTests(DesktopTestEnvironment environment) : DesktopTestBase(environment)
{
    public static TheoryData<string> CancellationMethods => ["escape", "right-click", "zero-area", "alt-tab"];

    [Theory]
    [MemberData(nameof(CancellationMethods))]
    public async Task CancellationPreservesClipboardAndCleansUp(string method)
    {
        MonitorInfo monitor = Environment.PrimaryMonitor;
        string sentinel = $"desktop-cancel-{method}-{Guid.NewGuid():N}";
        using ClipboardScope clipboard = new(sentinel);
        (ScreenCapHelperProcess process, _) = await LaunchOnAsync(monitor);
        await using (process)
        {
            switch (method)
            {
                case "escape":
                    NativeInput.KeyPress(NativeInput.Escape);
                    break;
                case "right-click":
                    NativeInput.MouseClick(MouseButton.Right);
                    break;
                case "zero-area":
                    NativePoint point = DesktopTestEnvironment.Inset(monitor, 100, 100);
                    NativeInput.Drag(point, point);
                    break;
                case "alt-tab":
                    NativeInput.KeyChord(NativeInput.Alt, NativeInput.Tab);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(method));
            }

            await process.WaitForNoOverlayAsync();
            Assert.False(process.HasExited);
            Assert.Equal(sentinel, ClipboardScope.GetText());
            Assert.Equal(0, await process.ExitThroughTrayAsync());
        }

        Environment.AssertClean();
    }

    [Fact]
    public async Task NonEscapeKeyAndOtherMouseButtonsAreIgnored()
    {
        MonitorInfo monitor = Environment.PrimaryMonitor;
        using ClipboardScope clipboard = new($"desktop-ignored-{Guid.NewGuid():N}");
        (ScreenCapHelperProcess process, _) = await LaunchOnAsync(monitor);
        await using (process)
        {
            NativeInput.KeyPress(NativeInput.LetterA);
            NativeInput.MouseClick(MouseButton.Middle);
            NativeInput.MouseClick(MouseButton.X);
            await Task.Delay(150);
            Assert.False(process.HasExited);

            NativeInput.Drag(DesktopTestEnvironment.Inset(monitor, 100, 100), DesktopTestEnvironment.Inset(monitor, 160, 140));
            await process.WaitForNoOverlayAsync();
            Assert.Equal(Json(100, 100, 60, 40), ClipboardScope.GetText());
            Assert.Equal(0, await process.ExitThroughTrayAsync());
        }
    }
}
