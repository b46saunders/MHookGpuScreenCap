using Microsoft.Extensions.Configuration;
using Serilog;
using System.IO;

namespace MHookGpuScreenCap.TestHost;

internal static class LogBootstrapper
{
    public static string Configure()
    {
        var logDirectory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "logoutput"));
        Directory.CreateDirectory(logDirectory);
        var activeLogPath = Path.Combine(logDirectory, "log-latest.txt");
        RotateExistingLog(activeLogPath);
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Serilog:WriteTo:1:Args:path"] = activeLogPath })
            .Build();
        Log.Logger = new LoggerConfiguration().ReadFrom.Configuration(configuration).CreateLogger();
        return activeLogPath;
    }

    private static void RotateExistingLog(string activeLogPath)
    {
        if (!File.Exists(activeLogPath)) return;
        var directory = Path.GetDirectoryName(activeLogPath)!;
        var timestamp = DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss");
        var archivePath = Path.Combine(directory, $"log-latest.{timestamp}.old");
        for (var suffix = 1; File.Exists(archivePath); suffix++) archivePath = Path.Combine(directory, $"log-latest.{timestamp}.{suffix}.old");
        File.Move(activeLogPath, archivePath);
    }
}
