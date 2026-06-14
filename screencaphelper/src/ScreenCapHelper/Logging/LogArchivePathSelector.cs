using System.Globalization;
using System.IO;

namespace ScreenCapHelper.Logging;

internal static class LogArchivePathSelector
{
    internal static string Select(
        string directory,
        DateTimeOffset timestamp,
        Func<string, bool> fileExists)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(fileExists);

        string timestampText = timestamp.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string candidate = Path.Combine(directory, $"log-latest.{timestampText}.old");

        for (int suffix = 1; fileExists(candidate); suffix++)
        {
            candidate = Path.Combine(directory, $"log-latest.{timestampText}.{suffix}.old");
        }

        return candidate;
    }
}
