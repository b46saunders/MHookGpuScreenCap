using ScreenCapHelper.Logging;
using Serilog;

namespace ScreenCapHelper.Tests;

public sealed class LogBootstrapperTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"ScreenCapHelper.Tests.{Guid.NewGuid():N}");

    [Fact]
    public void ConfiguresFileLoggerAndRotatesExistingLog()
    {
        Directory.CreateDirectory(directory);
        File.Copy(GetAppSettingsPath(), Path.Combine(directory, "appsettings.json"));
        string activeLogPath = Path.Combine(directory, "log-latest.txt");
        File.WriteAllText(activeLogPath, "previous run");
        DateTimeOffset timestamp = new(2026, 6, 14, 12, 34, 56, TimeSpan.Zero);

        LogBootstrapResult result = LogBootstrapper.Configure(directory, timestamp);
        Log.Information("test message");
        Log.CloseAndFlush();

        Assert.True(result.Succeeded, result.Exception?.ToString());
        Assert.Equal(activeLogPath, result.ActiveLogPath);
        Assert.True(File.Exists(activeLogPath));
        Assert.Contains("test message", File.ReadAllText(activeLogPath), StringComparison.Ordinal);
        Assert.Equal(
            "previous run",
            File.ReadAllText(Path.Combine(directory, "log-latest.20260614-123456.old")));
    }

    [Fact]
    public void ReturnsFailureInsteadOfThrowingWhenConfigurationIsUnavailable()
    {
        Directory.CreateDirectory(directory);

        LogBootstrapResult result = LogBootstrapper.Configure(
            directory,
            new DateTimeOffset(2026, 6, 14, 12, 34, 56, TimeSpan.Zero));

        Assert.False(result.Succeeded);
        Assert.NotNull(result.Exception);
        Assert.Equal(Path.Combine(directory, "log-latest.txt"), result.ActiveLogPath);
    }

    public void Dispose()
    {
        Log.CloseAndFlush();
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string GetAppSettingsPath()
    {
        return Path.Combine(AppContext.BaseDirectory, "appsettings.json");
    }
}
