using Microsoft.Extensions.Configuration;

namespace MHookGpuScreenCap.Testing.Configuration;

public static class SettingsLoader
{
    public static HarnessSettings Load(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Path.GetDirectoryName(fullPath)!)
            .AddJsonFile(Path.GetFileName(fullPath), optional: false, reloadOnChange: false)
            .Build();

        return configuration.Get<HarnessSettings>() ?? throw new InvalidDataException($"Settings file '{fullPath}' did not contain a valid settings object.");
    }
}
