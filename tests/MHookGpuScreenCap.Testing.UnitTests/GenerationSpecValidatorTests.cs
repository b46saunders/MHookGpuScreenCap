using MHookGpuScreenCap.Testing.Fixtures;
using MHookGpuScreenCap.Testing.Validation;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class GenerationSpecValidatorTests
{
    [Fact]
    public void Validate_AggregatesBoundsIdsTimestampsAndTargets()
    {
        var spec = new GenerationSpec
        {
            VideoWidth = 100,
            VideoHeight = 50,
            VideoDurationMilliseconds = 1_000,
            Checkpoints =
            [
                new GenerationCheckpoint { Id = "same", TimestampMilliseconds = 2_000, Regions = [new GenerationRegion { Id = "line", Rectangle = new PixelRegion { Left = 90, Width = 20, Height = 10 } }] },
                new GenerationCheckpoint { Id = "same", Regions = [] }
            ]
        };

        var result = GenerationSpecValidator.Validate(spec, ["missing"]);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, x => x.Contains("Duplicate checkpoint", StringComparison.Ordinal));
        Assert.Contains(result.Errors, x => x.Contains("video duration", StringComparison.Ordinal));
        Assert.Contains(result.Errors, x => x.Contains("outside", StringComparison.Ordinal));
        Assert.Contains(result.Errors, x => x.Contains("Unknown checkpoint", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_AcceptsValidManualDefinitions()
    {
        var spec = ValidSpec();
        Assert.True(GenerationSpecValidator.Validate(spec, ["intro"]).IsValid);
    }

    internal static GenerationSpec ValidSpec() => new()
    {
        VideoWidth = 1920,
        VideoHeight = 1080,
        VideoDurationMilliseconds = 5_000,
        Checkpoints = [new GenerationCheckpoint { Id = "intro", TimestampMilliseconds = 500, Regions = [new GenerationRegion { Id = "line-1", Rectangle = new PixelRegion { Left = 10, Top = 20, Width = 300, Height = 40 } }] }]
    };
}
