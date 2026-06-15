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

    internal async Task<ScreenCapHelperProcess> LaunchResidentAsync(MonitorInfo monitor)
    {
        NativeWindows.SetCursorPosition(monitor.Bounds.Left + monitor.Bounds.Width / 2, monitor.Bounds.Top + monitor.Bounds.Height / 2);
        ScreenCapHelperProcess process = Environment.Launch();
        try
        {
            await process.WaitForTrayAsync();
            return process;
        }
        catch
        {
            await process.DisposeAsync();
            throw;
        }
    }

    internal async Task<(ScreenCapHelperProcess Process, WindowInfo Overlay)> LaunchOnAsync(MonitorInfo monitor)
    {
        ScreenCapHelperProcess process = await LaunchResidentAsync(monitor);
        try
        {
            return (process, await CaptureByHotKeyAsync(process));
        }
        catch
        {
            await process.DisposeAsync();
            throw;
        }
    }

    internal static async Task<WindowInfo> CaptureByHotKeyAsync(ScreenCapHelperProcess process)
    {
        NativeInput.KeyChord(NativeInput.Control, NativeInput.Alt, NativeInput.LetterP);
        return await ActivateOverlayAsync(process);
    }

    internal static async Task<WindowInfo> CaptureByTrayAsync(ScreenCapHelperProcess process)
    {
        await process.InvokeTrayCaptureAsync();
        return await ActivateOverlayAsync(process);
    }

    private static async Task<WindowInfo> ActivateOverlayAsync(ScreenCapHelperProcess process)
    {
        WindowInfo overlay = await process.WaitForOverlayAsync();
            Assert.True(NativeWindows.TryActivate(overlay.Handle), "Could not activate the selection overlay.");
            await NativeWindows.WaitForForegroundAsync(overlay.Handle);
        return overlay;
    }

    internal static void AssertNoConsoleOrDialog(ScreenCapHelperProcess process)
    {
        Assert.DoesNotContain(process.Windows(), window => window.ClassName == "ConsoleWindowClass");
        Assert.DoesNotContain(process.Windows(), window => window.ClassName == "#32770");
    }

    internal static string Json(int x, int y, int width, int height) =>
        $"{{\"x\":{x},\"y\":{y},\"width\":{width},\"height\":{height}}}";
}
