namespace MHookGpuScreenCap.IntegrationTests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DesktopTestCollection : ICollectionFixture<DesktopFixture>
{
    public const string Name = "Desktop integration";
}
