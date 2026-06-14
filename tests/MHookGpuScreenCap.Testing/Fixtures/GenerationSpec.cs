using System.Text.Json;

namespace MHookGpuScreenCap.Testing.Fixtures;

public sealed class GenerationSpec
{
    public int SchemaVersion { get; init; } = 1;
    public int VideoWidth { get; init; }
    public int VideoHeight { get; init; }
    public long VideoDurationMilliseconds { get; init; }
    public IReadOnlyList<GenerationCheckpoint> Checkpoints { get; init; } = [];

    public static GenerationSpec Load(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<GenerationSpec>(stream, FixtureManifest.SerializerOptions)
            ?? throw new InvalidDataException($"Generation spec '{path}' was empty.");
    }
}

public sealed class GenerationCheckpoint
{
    public string Id { get; init; } = string.Empty;
    public long TimestampMilliseconds { get; init; }
    public int? TimingToleranceMilliseconds { get; init; }
    public IReadOnlyList<GenerationRegion> Regions { get; init; } = [];
}

public sealed class GenerationRegion
{
    public string Id { get; init; } = string.Empty;
    public PixelRegion Rectangle { get; init; } = new();
    public double? TextSimilarity { get; init; }
    public double? MinimumMeanConfidence { get; init; }
    public int? PerceptualHashDistance { get; init; }
    public double? Ssim { get; init; }
}
