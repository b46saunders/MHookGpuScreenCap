using MHookGpuScreenCap.Testing.Tooling;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class ArtifactIOTests
{
    [Fact]
    public void WriteBgraPng_WritesLosslessPngSignature()
    {
        var directory = Directory.CreateTempSubdirectory("mhook-png-");
        try
        {
            var path = Path.Combine(directory.FullName, "pixel.png");
            ArtifactIO.WriteBgraPng(path, [0, 0, 255, 255], 1, 1);
            Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, File.ReadAllBytes(path).Take(8));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
