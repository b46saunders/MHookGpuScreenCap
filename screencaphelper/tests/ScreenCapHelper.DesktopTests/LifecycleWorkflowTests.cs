using ScreenCapHelper.DesktopTests.Infrastructure;

namespace ScreenCapHelper.DesktopTests;

public sealed class LifecycleWorkflowTests(DesktopTestEnvironment environment) : DesktopTestBase(environment)
{
    [Fact]
    public async Task ReusesOneProcessAcrossHotKeyTrayAndCancellationCyclesThenExitsThroughTray()
    {
        MonitorInfo monitor = Environment.PrimaryMonitor;
        using ClipboardScope clipboard = new($"desktop-resident-{Guid.NewGuid():N}");
        await using ScreenCapHelperProcess process = await LaunchResidentAsync(monitor);

        _ = await CaptureByHotKeyAsync(process);
        NativeInput.Drag(DesktopTestEnvironment.Inset(monitor, 100, 100), DesktopTestEnvironment.Inset(monitor, 180, 160));
        await process.WaitForNoOverlayAsync();
        Assert.False(process.HasExited);
        Assert.Equal(Json(100, 100, 80, 60), ClipboardScope.GetText());

        _ = await CaptureByTrayAsync(process);
        NativeInput.KeyPress(NativeInput.Escape);
        await process.WaitForNoOverlayAsync();
        Assert.False(process.HasExited);
        Assert.Equal(Json(100, 100, 80, 60), ClipboardScope.GetText());

        _ = await CaptureByHotKeyAsync(process);
        NativeInput.Drag(DesktopTestEnvironment.Inset(monitor, 120, 110), DesktopTestEnvironment.Inset(monitor, 170, 150));
        await process.WaitForNoOverlayAsync();
        Assert.False(process.HasExited);
        Assert.Equal(Json(120, 110, 50, 40), ClipboardScope.GetText());

        Assert.Equal(0, await process.ExitThroughTrayAsync());
        Environment.AssertClean();
    }

    [Fact]
    public async Task SecondInstanceIsRejectedAndMutexCanBeReacquired()
    {
        MonitorInfo monitor = Environment.PrimaryMonitor;
        (ScreenCapHelperProcess owner, _) = await LaunchOnAsync(monitor);
        await using (owner)
        {
            await using ScreenCapHelperProcess second = Environment.Launch();
            Assert.Equal(2, await second.WaitForExitAsync());
            Assert.Empty(second.Windows());

            NativeInput.KeyPress(NativeInput.Escape);
            await owner.WaitForNoOverlayAsync();
            Assert.Equal(0, await owner.ExitThroughTrayAsync());
        }

        ScreenCapHelperProcess third = await LaunchResidentAsync(monitor);
        await using (third)
        {
            Assert.Equal(0, await third.ExitThroughTrayAsync());
        }

        Environment.AssertClean();
    }

    [Fact]
    public async Task NamedWaitHandleCollisionShowsExactlyOneStartupFailure()
    {
        using EventWaitHandle collision = new(false, EventResetMode.ManualReset, "Local\\ScreenCapHelper.SelectionOverlay");
        await using ScreenCapHelperProcess process = Environment.Launch();
        WindowInfo dialog = await process.WaitForDialogAsync();
        Assert.DoesNotContain(process.Windows(), window => window.Visible && window.ClassName != "#32770");
        Assert.Single(process.Windows(), window => window.Visible && window.ClassName == "#32770");
        Assert.Contains("Could not start screen selection.", DialogProbe.ReadMessage(dialog), StringComparison.Ordinal);
        DialogProbe.Dismiss(dialog);
        Assert.Equal(3, await process.WaitForExitAsync());
        Environment.AssertClean();
    }
}
