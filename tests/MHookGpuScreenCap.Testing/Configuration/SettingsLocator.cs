namespace MHookGpuScreenCap.Testing.Configuration;

public static class SettingsLocator
{
    public const string EnvironmentVariableName = "MHOOK_TEST_SETTINGS";

    public static string? Find(string testAssemblyDirectory, string startDirectory, Func<string, string?>? getEnvironmentVariable = null)
    {
        getEnvironmentVariable ??= Environment.GetEnvironmentVariable;
        var overridePath = getEnvironmentVariable(EnvironmentVariableName);
        if (!string.IsNullOrWhiteSpace(overridePath)) return File.Exists(overridePath) ? Path.GetFullPath(overridePath) : null;

        var besideAssembly = Path.Combine(testAssemblyDirectory, "appsettings.json");
        if (File.Exists(besideAssembly)) return Path.GetFullPath(besideAssembly);

        var repositoryRoot = FindRepositoryRoot(startDirectory);
        var atRoot = repositoryRoot is null ? null : Path.Combine(repositoryRoot, "appsettings.json");
        return atRoot is not null && File.Exists(atRoot) ? Path.GetFullPath(atRoot) : null;
    }

    public static string? FindRepositoryRoot(string startDirectory)
    {
        for (var directory = new DirectoryInfo(Path.GetFullPath(startDirectory)); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MHookGpuScreenCap.sln")) || Directory.Exists(Path.Combine(directory.FullName, ".git"))) return directory.FullName;
        }

        return null;
    }
}
