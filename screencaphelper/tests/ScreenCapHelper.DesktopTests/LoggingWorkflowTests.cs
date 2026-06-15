using ScreenCapHelper.DesktopTests.Infrastructure;

namespace ScreenCapHelper.DesktopTests;

public sealed class LoggingWorkflowTests(DesktopTestEnvironment environment) : DesktopTestBase(environment)
{
    [Fact]
    public async Task GracefulRunsCreateRotateAndFlushLogs()
    {
        MonitorInfo monitor = Environment.PrimaryMonitor;
        LogProbe logs = new(Environment.ExecutablePath);
        logs.Clear();

        (ScreenCapHelperProcess cancelled, _) = await LaunchOnAsync(monitor);
        await using (cancelled)
        {
            NativeInput.KeyPress(NativeInput.Escape);
            await cancelled.WaitForNoOverlayAsync();
            Assert.Equal(0, await cancelled.ExitThroughTrayAsync());
        }

        string cancellationLog = await logs.WaitForActiveContainsAsync("Selection cancelled: \"Escape\"");
        Assert.Contains("ScreenCapHelper starting", cancellationLog, StringComparison.Ordinal);
        Assert.Contains("physical bounds", cancellationLog, StringComparison.Ordinal);
        Assert.Contains("DPI", cancellationLog, StringComparison.Ordinal);
        Assert.Contains("Selection cancelled: \"Escape\"", cancellationLog, StringComparison.Ordinal);
        Assert.Contains("shutting down with exit code 0", cancellationLog, StringComparison.Ordinal);

        using ClipboardScope clipboard = new($"desktop-logging-{Guid.NewGuid():N}");
        (ScreenCapHelperProcess succeeded, _) = await LaunchOnAsync(monitor);
        await using (succeeded)
        {
            NativeInput.Drag(DesktopTestEnvironment.Inset(monitor, 100, 100), DesktopTestEnvironment.Inset(monitor, 180, 160));
            await succeeded.WaitForNoOverlayAsync();
            Assert.Equal(0, await succeeded.ExitThroughTrayAsync());
        }

        logs.AssertSingleTimestampedArchive();
        string successLog = await logs.WaitForActiveContainsAsync("shutting down with exit code 0");
        Assert.Contains("Selection completed at (100,100) with size (80,60)", successLog, StringComparison.Ordinal);
        Assert.Contains("Clipboard write attempt 1 of 5", successLog, StringComparison.Ordinal);
        Assert.Contains("Clipboard write succeeded after 1 attempt(s)", successLog, StringComparison.Ordinal);
        Assert.Contains("shutting down with exit code 0", successLog, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnwritableActiveLogPathDoesNotBlockCancellation()
    {
        string sourceDirectory = Path.GetDirectoryName(Environment.ExecutablePath)!;
        string testDirectory = Path.Combine(Path.GetTempPath(), $"ScreenCapHelper.DesktopTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(testDirectory);
        try
        {
            foreach (string sourcePath in Directory.EnumerateFiles(sourceDirectory))
            {
                if (Path.GetFileName(sourcePath).StartsWith("log-latest", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                File.Copy(sourcePath, Path.Combine(testDirectory, Path.GetFileName(sourcePath)));
            }

            Directory.CreateDirectory(Path.Combine(testDirectory, "log-latest.txt"));
            MonitorInfo monitor = Environment.PrimaryMonitor;
            NativeWindows.SetCursorPosition(
                monitor.Bounds.Left + monitor.Bounds.Width / 2,
                monitor.Bounds.Top + monitor.Bounds.Height / 2);
            await using ScreenCapHelperProcess process = ScreenCapHelperProcess.Start(
                Path.Combine(testDirectory, "ScreenCapHelper.exe"));
            WindowInfo overlay = await process.WaitForOverlayAsync();
            Assert.True(NativeWindows.TryActivate(overlay.Handle));
            await NativeWindows.WaitForForegroundAsync(overlay.Handle);
            AssertNoConsoleOrDialog(process);
            NativeInput.KeyPress(NativeInput.Escape);
            await process.WaitForNoOverlayAsync();
            Assert.Equal(0, await process.ExitThroughTrayAsync());
            Assert.DoesNotContain(process.Windows(), window => window.ClassName == "#32770");
        }
        finally
        {
            Directory.Delete(testDirectory, recursive: true);
        }

        Environment.AssertClean();
    }
}
