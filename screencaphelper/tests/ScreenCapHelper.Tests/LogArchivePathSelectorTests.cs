using ScreenCapHelper.Logging;

namespace ScreenCapHelper.Tests;

public sealed class LogArchivePathSelectorTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 6, 14, 12, 34, 56, TimeSpan.Zero);

    [Fact]
    public void SelectsTimestampedArchiveWhenThereIsNoCollision()
    {
        string result = LogArchivePathSelector.Select("C:\\logs", Timestamp, _ => false);

        Assert.Equal("C:\\logs\\log-latest.20260614-123456.old", result);
    }

    [Fact]
    public void SelectsFirstAvailableNumericSuffix()
    {
        HashSet<string> existing = new(StringComparer.OrdinalIgnoreCase)
        {
            "C:\\logs\\log-latest.20260614-123456.old",
            "C:\\logs\\log-latest.20260614-123456.1.old",
            "C:\\logs\\log-latest.20260614-123456.2.old",
        };

        string result = LogArchivePathSelector.Select("C:\\logs", Timestamp, existing.Contains);

        Assert.Equal("C:\\logs\\log-latest.20260614-123456.3.old", result);
    }
}
