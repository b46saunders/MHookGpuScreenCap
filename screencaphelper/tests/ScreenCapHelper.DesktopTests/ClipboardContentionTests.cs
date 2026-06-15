using ScreenCapHelper.DesktopTests.Infrastructure;

namespace ScreenCapHelper.DesktopTests;

public sealed class ClipboardContentionTests(DesktopTestEnvironment environment) : DesktopTestBase(environment)
{
    [Fact]
    public async Task TransientClipboardLockRetriesThenSucceeds()
    {
        MonitorInfo monitor = Environment.PrimaryMonitor;
        using ClipboardScope clipboard = new($"desktop-transient-{Guid.NewGuid():N}");
        LogProbe logs = new(Environment.ExecutablePath);
        logs.Clear();
        (ScreenCapHelperProcess process, _) = await LaunchOnAsync(monitor);
        await using (process)
        {
            using (ClipboardLock clipboardLock = new())
            {
                NativeInput.Drag(DesktopTestEnvironment.Inset(monitor, 100, 100), DesktopTestEnvironment.Inset(monitor, 180, 160));
                _ = await logs.WaitForActiveContainsAsync("Clipboard write attempt 2 of 5", TimeSpan.FromSeconds(4));
            }

            await process.WaitForNoOverlayAsync();
            Assert.Equal(Json(100, 100, 80, 60), ClipboardScope.GetText());
            string log = await logs.WaitForActiveContainsAsync("Clipboard write succeeded after", TimeSpan.FromSeconds(3));
            Assert.Contains("Clipboard write attempt 2 of 5", log, StringComparison.Ordinal);
            Assert.Contains("Clipboard write succeeded after", log, StringComparison.Ordinal);
            Assert.Equal(0, await process.ExitThroughTrayAsync());
        }
    }

    [Fact]
    public async Task ExhaustedClipboardLockShowsAttemptedJsonOnceAndPreservesClipboard()
    {
        MonitorInfo monitor = Environment.PrimaryMonitor;
        string sentinel = $"desktop-exhausted-{Guid.NewGuid():N}";
        string expectedJson = Json(100, 100, 80, 60);
        using ClipboardScope clipboard = new(sentinel);
        (ScreenCapHelperProcess process, _) = await LaunchOnAsync(monitor);
        await using (process)
        {
            WindowInfo dialog;
            using (ClipboardLock clipboardLock = new())
            {
                NativeInput.Drag(DesktopTestEnvironment.Inset(monitor, 100, 100), DesktopTestEnvironment.Inset(monitor, 180, 160));
                dialog = await process.WaitForDialogAsync();
                Assert.Single(process.Windows(), window => window.Visible && window.ClassName == "#32770");
                string message = DialogProbe.ReadMessage(dialog);
                Assert.Contains("Could not copy the selection to the clipboard.", message, StringComparison.Ordinal);
                Assert.Contains(expectedJson, message, StringComparison.Ordinal);
            }

            Assert.Equal(sentinel, ClipboardScope.GetText());
            DialogProbe.Dismiss(dialog);
            await process.WaitForNoOverlayAsync();
            Assert.False(process.HasExited);
            Assert.Equal(0, await process.ExitThroughTrayAsync());
        }

        Environment.AssertClean();
    }
}
