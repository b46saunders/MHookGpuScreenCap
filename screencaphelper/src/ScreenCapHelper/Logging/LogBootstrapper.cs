using System.IO;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace ScreenCapHelper.Logging;

public static class LogBootstrapper
{
    public static LogBootstrapResult Configure()
    {
        return Configure(AppContext.BaseDirectory, DateTimeOffset.Now);
    }

    internal static LogBootstrapResult Configure(string baseDirectory, DateTimeOffset timestamp)
    {
        string activeLogPath = Path.Combine(baseDirectory, "log-latest.txt");

        try
        {
            RotateExistingLog(activeLogPath, timestamp);

            IConfigurationRoot configuration = new ConfigurationBuilder()
                .SetBasePath(baseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Serilog:WriteTo:1:Args:path"] = activeLogPath,
                })
                .Build();

            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(configuration)
                .CreateLogger();

            return new LogBootstrapResult(true, activeLogPath, null);
        }
        catch (Exception exception)
        {
            TryCloseLogger();
            Log.Logger = new LoggerConfiguration().CreateLogger();
            return new LogBootstrapResult(false, activeLogPath, exception);
        }
    }

    private static void RotateExistingLog(string activeLogPath, DateTimeOffset timestamp)
    {
        if (!File.Exists(activeLogPath))
        {
            return;
        }

        string directory = Path.GetDirectoryName(activeLogPath)
            ?? throw new InvalidOperationException("The active log path has no directory.");
        string archivePath = LogArchivePathSelector.Select(directory, timestamp, File.Exists);
        File.Move(activeLogPath, archivePath);
    }

    private static void TryCloseLogger()
    {
        try
        {
            Log.CloseAndFlush();
        }
        catch (Exception)
        {
        }
    }
}
