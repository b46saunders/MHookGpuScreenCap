using System.Diagnostics;
using System.Windows;
using ScreenCapHelper.Logging;
using ScreenCapHelper.Monitoring;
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
        }
        catch (Exception exception)
        {
            Log.Error(exception, "ScreenCapHelper monitor discovery failed");
            Debug.WriteLine($"ScreenCapHelper monitor discovery failed: {exception}");
        }
        finally
        {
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
}
