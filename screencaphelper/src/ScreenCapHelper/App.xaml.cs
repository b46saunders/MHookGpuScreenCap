using System.Diagnostics;
using System.Windows;
using ScreenCapHelper.Monitoring;

namespace ScreenCapHelper;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            MonitorSnapshot monitor = new MonitorService().GetMonitorAtCursor();
            Debug.WriteLine(
                $"ScreenCapHelper monitor: {monitor.DeviceName} " +
                $"bounds=({monitor.Bounds.X},{monitor.Bounds.Y},{monitor.Bounds.Width},{monitor.Bounds.Height}) " +
                $"dpi=({monitor.DpiX},{monitor.DpiY})");
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"ScreenCapHelper monitor discovery failed: {exception}");
        }
        finally
        {
            Shutdown();
        }
    }
}
