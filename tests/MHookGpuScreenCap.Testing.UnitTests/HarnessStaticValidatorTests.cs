using MHookGpuScreenCap.Testing.Configuration;
using MHookGpuScreenCap.Testing.Fixtures;
using MHookGpuScreenCap.Testing.Validation;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class HarnessStaticValidatorTests
{
    [Fact]
    public void Validate_AggregatesSettingsAndManifestErrors()
    {
        var settings = new HarnessSettings { Ocr = new OcrSettings { MaxThreads = 0 }, Thresholds = new ThresholdSettings { TextSimilarity = 2, Ssim = -1 } };
        var manifest = new FixtureManifest
        {
            SchemaVersion = 2, VideoWidth = 100, VideoHeight = 100,
            Checkpoints =
            [
                new CheckpointDefinition { Id = "same", Regions = [new RegionDefinition { Id = "line", Rectangle = new PixelRegion { Left = 90, Width = 20, Height = 10 } }] },
                new CheckpointDefinition { Id = "same" }
            ],
            Milestones = [new MilestoneDefinition { CheckpointId = "missing" }]
        };

        var result = HarnessStaticValidator.Validate(settings, manifest, Environment.CurrentDirectory, includeFileChecks: false);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Ocr.ModelPath", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("Duplicate checkpoint", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("outside the native video bounds", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("unknown checkpoint", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_AcceptsValidFoundationalModelsWithoutFileChecks()
    {
        var settings = new HarnessSettings { Ocr = new OcrSettings { ModelPath = "model.onnx", DictPath = "dict.txt", MaxThreads = 4 } };
        var manifest = new FixtureManifest
        {
            SchemaVersion = 1, VideoWidth = 1920, VideoHeight = 1080,
            Checkpoints = [new CheckpointDefinition { Id = "intro", Regions = [new RegionDefinition { Id = "line-1", Rectangle = new PixelRegion { Left = 10, Top = 20, Width = 300, Height = 50 } }] }]
        };

        var result = HarnessStaticValidator.Validate(settings, manifest, Environment.CurrentDirectory, includeFileChecks: false);
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void ValidateDesktop_AggregatesPlatformAndOutputErrors()
    {
        var snapshot = new DesktopPrerequisiteSnapshot(false, false, false, false, new PixelRegion { Width = 100, Height = 100 });

        var result = HarnessStaticValidator.ValidateDesktop(snapshot, new PixelRegion { Left = 90, Top = 90, Width = 20, Height = 20 });

        Assert.Equal(4, result.Errors.Count);
        Assert.Contains(result.Errors, error => error.Contains("Windows", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("fit entirely", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateDesktop_AllowsHdrOutput()
    {
        var snapshot = new DesktopPrerequisiteSnapshot(true, true, true, false, new PixelRegion { Width = 1920, Height = 1080 });

        var result = HarnessStaticValidator.ValidateDesktop(snapshot, new PixelRegion { Width = 1574, Height = 866 });

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void Validate_GenerationModeDoesNotRequireApprovedManifest()
    {
        var settings = new HarnessSettings
        {
            Ocr = new OcrSettings { ModelPath = "model.onnx", DictPath = "dict.txt", MaxThreads = 4 },
            Assets = new AssetSettings { VideoPath = "video.mp4", ManifestPath = "missing-approved.json" }
        };

        var result = HarnessStaticValidator.Validate(settings, null, Environment.CurrentDirectory, includeFileChecks: false, requireManifestFile: false);

        Assert.DoesNotContain(result.Errors, error => error.Contains("ManifestPath", StringComparison.Ordinal));
    }
}
