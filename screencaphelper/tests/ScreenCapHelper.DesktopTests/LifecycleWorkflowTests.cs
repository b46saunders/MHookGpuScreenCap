using ScreenCapHelper.DesktopTests.Infrastructure;

namespace ScreenCapHelper.DesktopTests;

public sealed class LifecycleWorkflowTests(DesktopTestEnvironment environment) : DesktopTestBase(environment)
{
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
            Assert.Equal(1, await owner.WaitForExitAsync());
        }

        (ScreenCapHelperProcess third, _) = await LaunchOnAsync(monitor);
        await using (third)
        {
            NativeInput.KeyPress(NativeInput.Escape);
            Assert.Equal(1, await third.WaitForExitAsync());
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
