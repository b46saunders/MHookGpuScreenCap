using System.Diagnostics;

namespace ScreenCapHelper.DesktopTests.Infrastructure;

public sealed class DesktopTestEnvironment : IAsyncLifetime
{
    private readonly List<ScreenCapHelperProcess> launchedProcesses = [];
    private NativePoint originalCursor;
    private IntPtr originalForeground;
    private bool desktopStateCaptured;

    internal string SolutionDirectory { get; private set; } = string.Empty;

    internal string ExecutablePath => Path.Combine(
        SolutionDirectory,
        "src",
        "ScreenCapHelper",
        "bin",
        "Release",
        "net9.0-windows",
        "ScreenCapHelper.exe");

    internal IReadOnlyList<MonitorInfo> Monitors { get; private set; } = [];

    public Task InitializeAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Desktop integration tests require Windows.");
        }

        if (!Environment.UserInteractive)
        {
            throw new InvalidOperationException("Desktop integration tests require an interactive user session.");
        }

        NativeWindows.EnablePerMonitorV2();
        SolutionDirectory = FindSolutionDirectory(AppContext.BaseDirectory);
        if (!File.Exists(ExecutablePath))
        {
            throw new FileNotFoundException("Build ScreenCapHelper in Release before running desktop tests.", ExecutablePath);
        }

        originalCursor = NativeWindows.GetCursorPosition();
        originalForeground = NativeWindows.GetForeground();
        Monitors = NativeWindows.GetMonitors();
        if (Monitors.Count == 0)
        {
            throw new InvalidOperationException("No attached monitors were found.");
        }

        desktopStateCaptured = true;

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        foreach (ScreenCapHelperProcess process in launchedProcesses)
        {
            await process.DisposeAsync();
        }

        launchedProcesses.Clear();
        if (!desktopStateCaptured)
        {
            return;
        }

        NativeWindows.SetCursorPosition(originalCursor.X, originalCursor.Y);
        if (originalForeground != IntPtr.Zero)
        {
            _ = NativeWindows.TryActivate(originalForeground);
        }

    }

    internal ScreenCapHelperProcess Launch()
    {
        ScreenCapHelperProcess process = ScreenCapHelperProcess.Start(ExecutablePath);
        launchedProcesses.Add(process);
        return process;
    }

    internal MonitorInfo PrimaryMonitor => Monitors.Single(monitor => monitor.Primary);

    internal static NativePoint Inset(MonitorInfo monitor, int x, int y) =>
        new(monitor.Bounds.Left + x, monitor.Bounds.Top + y);

    internal void AssertClean()
    {
        Assert.DoesNotContain(launchedProcesses, process => !process.HasExited);
    }

    private static string FindSolutionDirectory(string start)
    {
        DirectoryInfo? directory = new(start);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ScreenCapHelper.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException($"Could not locate ScreenCapHelper.sln from {start}.");
    }

}

[CollectionDefinition(Name)]
public sealed class DesktopIntegrationCollection : ICollectionFixture<DesktopTestEnvironment>
{
    public const string Name = "DesktopIntegration";
}
