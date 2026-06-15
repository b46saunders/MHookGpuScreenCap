using System.Diagnostics;

namespace ScreenCapHelper.DesktopTests.Infrastructure;

public sealed class DesktopTestEnvironment : IAsyncLifetime
{
    private NativePoint originalCursor;
    private IntPtr originalForeground;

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

        KillSuiteProcesses();
        originalCursor = NativeWindows.GetCursorPosition();
        originalForeground = NativeWindows.GetForeground();
        Monitors = NativeWindows.GetMonitors();
        if (Monitors.Count == 0)
        {
            throw new InvalidOperationException("No attached monitors were found.");
        }

        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        KillSuiteProcesses();
        NativeWindows.SetCursorPosition(originalCursor.X, originalCursor.Y);
        if (originalForeground != IntPtr.Zero)
        {
            _ = NativeWindows.TryActivate(originalForeground);
        }

        return Task.CompletedTask;
    }

    internal ScreenCapHelperProcess Launch() => ScreenCapHelperProcess.Start(ExecutablePath);

    internal MonitorInfo PrimaryMonitor => Monitors.Single(monitor => monitor.Primary);

    internal static NativePoint Inset(MonitorInfo monitor, int x, int y) =>
        new(monitor.Bounds.Left + x, monitor.Bounds.Top + y);

    internal void AssertClean()
    {
        Process[] processes = Process.GetProcessesByName("ScreenCapHelper");
        try
        {
            Assert.Empty(processes);
        }
        finally
        {
            foreach (Process process in processes)
            {
                process.Dispose();
            }
        }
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

    private static void KillSuiteProcesses()
    {
        foreach (Process process in Process.GetProcessesByName("ScreenCapHelper"))
        {
            using (process)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                }
                catch (InvalidOperationException)
                {
                }
            }
        }
    }
}

[CollectionDefinition(Name)]
public sealed class DesktopIntegrationCollection : ICollectionFixture<DesktopTestEnvironment>
{
    public const string Name = "DesktopIntegration";
}
