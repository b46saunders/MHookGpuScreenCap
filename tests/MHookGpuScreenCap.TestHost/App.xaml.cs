using System.Windows;
using Serilog;

namespace MHookGpuScreenCap.TestHost;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        var logPath = LogBootstrapper.Configure();
        Log.Information("Test host starting. Active log: {LogPath}", logPath);
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("Test host shutting down");
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
