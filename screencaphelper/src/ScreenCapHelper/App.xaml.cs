using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using ScreenCapHelper.Domain;
using ScreenCapHelper.Logging;
using ScreenCapHelper.Monitoring;
using ScreenCapHelper.Selection;
using Serilog;

namespace ScreenCapHelper;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        LogBootstrapResult logResult = LogBootstrapper.Configure();
        if (!logResult.Succeeded)
        {
            Debug.WriteLine($"ScreenCapHelper logging unavailable: {logResult.Exception}");
        }

        try
        {
            Log.Information("ScreenCapHelper starting. Active log: {LogPath}", logResult.ActiveLogPath);
            MonitorSnapshot monitor = new MonitorService().GetMonitorAtCursor();
            Log.Information(
                "Pointer monitor {DeviceName} has physical bounds ({X},{Y},{Width},{Height}) and DPI ({DpiX},{DpiY})",
                monitor.DeviceName,
                monitor.Bounds.X,
                monitor.Bounds.Y,
                monitor.Bounds.Width,
                monitor.Bounds.Height,
                monitor.DpiX,
                monitor.DpiY);
            Debug.WriteLine(
                $"ScreenCapHelper monitor: {monitor.DeviceName} " +
                $"bounds=({monitor.Bounds.X},{monitor.Bounds.Y},{monitor.Bounds.Width},{monitor.Bounds.Height}) " +
                $"dpi=({monitor.DpiX},{monitor.DpiY})");

            SelectionWindow window = new(monitor);
            SelectionResult preview = CreateDiagnosticPreview(monitor);
            window.UpdateSelectionPreview(preview);
            window.Show();
            window.Activate();
            window.Focus();

            DispatcherTimer closeTimer = new(DispatcherPriority.ApplicationIdle)
            {
                Interval = TimeSpan.FromSeconds(2),
            };
            closeTimer.Tick += (_, _) =>
            {
                closeTimer.Stop();
                window.Close();
                Shutdown();
            };
            closeTimer.Start();
        }
        catch (Exception exception)
        {
            Log.Error(exception, "ScreenCapHelper monitor discovery failed");
            Debug.WriteLine($"ScreenCapHelper monitor discovery failed: {exception}");
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            Log.Information("ScreenCapHelper shutting down");
            Log.CloseAndFlush();
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"ScreenCapHelper logging shutdown failed: {exception}");
        }

        base.OnExit(e);
    }

    private static SelectionResult CreateDiagnosticPreview(MonitorSnapshot monitor)
    {
        int width = Math.Max(1, monitor.Bounds.Width / 2);
        int height = Math.Max(1, monitor.Bounds.Height / 2);
        return new SelectionResult(
            (monitor.Bounds.Width - width) / 2,
            (monitor.Bounds.Height - height) / 2,
            width,
            height);
    }
}
