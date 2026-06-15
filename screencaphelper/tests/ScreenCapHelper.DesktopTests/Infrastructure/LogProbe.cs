using System.Text.RegularExpressions;

namespace ScreenCapHelper.DesktopTests.Infrastructure;

internal sealed class LogProbe
{
    private readonly string directory;

    internal LogProbe(string executablePath)
    {
        directory = Path.GetDirectoryName(executablePath)!;
    }

    internal string ActivePath => Path.Combine(directory, "log-latest.txt");

    internal IReadOnlyList<string> Archives => Directory
        .EnumerateFiles(directory, "log-latest.*.old")
        .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    internal void Clear()
    {
        foreach (string path in Directory.EnumerateFiles(directory, "log-latest*"))
        {
            File.Delete(path);
        }
    }

    internal string ReadActive()
    {
        Assert.True(File.Exists(ActivePath), $"Active log was not created at {ActivePath}.");
        return File.ReadAllText(ActivePath);
    }

    internal async Task<string> WaitForActiveContainsAsync(string expected, TimeSpan? timeout = null)
    {
        DateTime deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(3));
        string content = string.Empty;
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(ActivePath))
            {
                using FileStream stream = new(ActivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using StreamReader reader = new(stream);
                content = await reader.ReadToEndAsync();
                if (content.Contains(expected, StringComparison.Ordinal))
                {
                    return content;
                }
            }

            await Task.Delay(50);
        }

        Assert.Fail($"Active log did not contain '{expected}'. Content:{Environment.NewLine}{content}");
        return content;
    }

    internal void AssertSingleTimestampedArchive()
    {
        string archive = Assert.Single(Archives);
        Assert.Matches(new Regex(@"log-latest\.\d{8}-\d{6}(?:\.\d+)?\.old$", RegexOptions.CultureInvariant), Path.GetFileName(archive));
    }
}
