namespace MHookGpuScreenCap.IntegrationTests;

public sealed class PhaseOneScaffoldTests
{
    [Fact]
    public void FixtureVideo_IsCopiedToTestOutput()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "example-capture.mp4");
        Assert.True(File.Exists(path), $"Expected fixture video at '{path}'.");
    }

    [Fact]
    public void TestHost_IsCopiedToKnownOutputDirectory()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestHost", "MHookGpuScreenCap.TestHost.exe");
        Assert.True(File.Exists(path), $"Expected test host at '{path}'.");
    }
}
