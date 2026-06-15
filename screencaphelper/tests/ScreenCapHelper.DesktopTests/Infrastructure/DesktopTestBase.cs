namespace ScreenCapHelper.DesktopTests.Infrastructure;

[Collection(DesktopIntegrationCollection.Name)]
[Trait("Category", "DesktopIntegration")]
public abstract class DesktopTestBase
{
    protected DesktopTestBase(DesktopTestEnvironment environment)
    {
        Environment = environment;
        environment.AssertClean();
    }

    internal DesktopTestEnvironment Environment { get; }

    internal async Task<(ScreenCapHelperProcess Process, WindowInfo Overlay)> LaunchOnAsync(MonitorInfo monitor)
    {
        NativeWindows.SetCursorPosition(monitor.Bounds.Left + monitor.Bounds.Width / 2, monitor.Bounds.Top + monitor.Bounds.Height / 2);
        ScreenCapHelperProcess process = Environment.Launch();
        try
        {
            WindowInfo overlay = await process.WaitForOverlayAsync();
            Assert.True(NativeWindows.TryActivate(overlay.Handle), "Could not activate the selection overlay.");
            await NativeWindows.WaitForForegroundAsync(overlay.Handle);
            return (process, overlay);
        }
        catch
        {
            await process.DisposeAsync();
            throw;
        }
    }

    internal static void AssertNoConsoleOrDialog(ScreenCapHelperProcess process)
    {
        Assert.DoesNotContain(process.Windows(), window => window.ClassName == "ConsoleWindowClass");
        Assert.DoesNotContain(process.Windows(), window => window.ClassName == "#32770");
    }

    internal static string Json(int x, int y, int width, int height) =>
        $"{{\"x\":{x},\"y\":{y},\"width\":{width},\"height\":{height}}}";
}
