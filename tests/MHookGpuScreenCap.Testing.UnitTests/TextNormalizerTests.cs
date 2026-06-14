using MHookGpuScreenCap.Testing.Tooling;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class TextNormalizerTests
{
    [Fact]
    public void Normalize_AppliesFixtureTextRules() =>
        Assert.Equal("hello-\"world\" 12", TextNormalizer.Normalize("  HELLO\u2014\u201cWorld\u201d\t12  "));
}
