using MHookGpuScreenCap.Testing.Configuration;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class SettingsLocatorTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"mhook-settings-{Guid.NewGuid():N}");

    public SettingsLocatorTests()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "MHookGpuScreenCap.sln"), string.Empty);
    }

    [Fact]
    public void Find_PrefersEnvironmentOverride()
    {
        var assemblyDirectory = Directory.CreateDirectory(Path.Combine(root, "tests", "bin")).FullName;
        var overridePath = Path.Combine(root, "override.json");
        File.WriteAllText(overridePath, "{}");
        File.WriteAllText(Path.Combine(assemblyDirectory, "appsettings.json"), "{}");
        Assert.Equal(Path.GetFullPath(overridePath), SettingsLocator.Find(assemblyDirectory, assemblyDirectory, _ => overridePath));
    }

    [Fact]
    public void Find_UsesAssemblyDirectoryBeforeRepositoryRoot()
    {
        var assemblyDirectory = Directory.CreateDirectory(Path.Combine(root, "tests", "bin")).FullName;
        var assemblySettings = Path.Combine(assemblyDirectory, "appsettings.json");
        File.WriteAllText(assemblySettings, "{}");
        File.WriteAllText(Path.Combine(root, "appsettings.json"), "{}");
        Assert.Equal(Path.GetFullPath(assemblySettings), SettingsLocator.Find(assemblyDirectory, assemblyDirectory, _ => null));
    }

    [Fact]
    public void Find_FallsBackToRepositoryRoot()
    {
        var assemblyDirectory = Directory.CreateDirectory(Path.Combine(root, "tests", "bin")).FullName;
        var rootSettings = Path.Combine(root, "appsettings.json");
        File.WriteAllText(rootSettings, "{}");
        Assert.Equal(Path.GetFullPath(rootSettings), SettingsLocator.Find(assemblyDirectory, assemblyDirectory, _ => null));
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
