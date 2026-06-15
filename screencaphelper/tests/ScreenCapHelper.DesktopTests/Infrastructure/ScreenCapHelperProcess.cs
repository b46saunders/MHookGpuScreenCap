using System.Diagnostics;

namespace ScreenCapHelper.DesktopTests.Infrastructure;

internal sealed class ScreenCapHelperProcess : IAsyncDisposable
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);
    private readonly Process process;
    private bool normalExitRequested;

    private ScreenCapHelperProcess(Process process)
    {
        this.process = process;
    }

    internal int Id => process.Id;
    internal bool HasExited => process.HasExited;

    internal static ScreenCapHelperProcess Start(string executablePath)
    {
        ProcessStartInfo startInfo = new(executablePath)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(executablePath)!,
        };
        return new ScreenCapHelperProcess(Process.Start(startInfo)
            ?? throw new InvalidOperationException("ScreenCapHelper did not start."));
    }

    internal async Task<WindowInfo> WaitForOverlayAsync(TimeSpan? timeout = null)
    {
        return await WaitForWindowAsync(
            window => window.Visible && window.ClassName != "#32770" && window.ClassName != "ConsoleWindowClass",
            "overlay",
            timeout);
    }

    internal async Task WaitForNoOverlayAsync(TimeSpan? timeout = null)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        TimeSpan limit = timeout ?? DefaultTimeout;
        while (stopwatch.Elapsed < limit)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"ScreenCapHelper {Id} exited unexpectedly with code {process.ExitCode}.");
            }

            if (!Windows().Any(window => window.Visible && window.ClassName != "#32770" && window.ClassName != "ConsoleWindowClass"))
            {
                return;
            }

            await Task.Delay(25);
        }

        throw new TimeoutException($"ScreenCapHelper {Id} still has a visible overlay.");
    }

    internal Task WaitForTrayAsync() => TrayAutomation.WaitForIconAsync();

    internal Task InvokeTrayCaptureAsync() => TrayAutomation.InvokeMenuItemAsync("Capture");

    internal async Task<int> ExitThroughTrayAsync()
    {
        normalExitRequested = true;
        await TrayAutomation.InvokeMenuItemAsync("Exit");
        return await WaitForExitAsync();
    }

    internal async Task<WindowInfo> WaitForDialogAsync(TimeSpan? timeout = null)
    {
        return await WaitForWindowAsync(window => window.Visible && window.ClassName == "#32770", "dialog", timeout);
    }

    internal IReadOnlyList<WindowInfo> Windows() => NativeWindows.GetTopLevelWindows(Id);

    internal async Task<int> WaitForExitAsync(TimeSpan? timeout = null)
    {
        using CancellationTokenSource cancellation = new(timeout ?? DefaultTimeout);
        try
        {
            await process.WaitForExitAsync(cancellation.Token);
        }
        catch (OperationCanceledException exception)
        {
            throw new TimeoutException(
                $"ScreenCapHelper {Id} did not exit. Windows:{Environment.NewLine}{NativeWindows.DescribeWindows(Id)}",
                exception);
        }

        return process.ExitCode;
    }

    public async ValueTask DisposeAsync()
    {
        if (!process.HasExited && !normalExitRequested)
        {
            process.Kill(entireProcessTree: true);
            using CancellationTokenSource cancellation = new(TimeSpan.FromSeconds(5));
            try
            {
                await process.WaitForExitAsync(cancellation.Token);
            }
            catch (OperationCanceledException)
            {
            }
        }

        process.Dispose();
    }

    private async Task<WindowInfo> WaitForWindowAsync(
        Func<WindowInfo, bool> predicate,
        string description,
        TimeSpan? timeout)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        TimeSpan limit = timeout ?? DefaultTimeout;
        while (stopwatch.Elapsed < limit)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException(
                    $"ScreenCapHelper {Id} exited with code {process.ExitCode} before its {description} appeared.");
            }

            WindowInfo[] matches = Windows().Where(predicate).ToArray();
            if (matches.Length == 1)
            {
                return matches[0];
            }

            if (matches.Length > 1)
            {
                throw new InvalidOperationException($"ScreenCapHelper {Id} created multiple {description} windows.");
            }

            await Task.Delay(25);
        }

        throw new TimeoutException(
            $"ScreenCapHelper {Id} did not create its {description}. Windows:{Environment.NewLine}{NativeWindows.DescribeWindows(Id)}");
    }
}
