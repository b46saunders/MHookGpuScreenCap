using System.Text.Json;
using System.Text.Json.Serialization;

namespace MHookGpuScreenCap.Testing.Fixtures;

public sealed class FixtureManifest
{
    public int SchemaVersion { get; init; }
    public int VideoWidth { get; init; }
    public int VideoHeight { get; init; }
    public IReadOnlyList<CheckpointDefinition> Checkpoints { get; init; } = [];
    public IReadOnlyList<MilestoneDefinition> Milestones { get; init; } = [];

    public static FixtureManifest Load(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<FixtureManifest>(stream, SerializerOptions) ?? throw new InvalidDataException($"Manifest '{path}' was empty.");
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, SerializerOptions);
    }

    public static JsonSerializerOptions SerializerOptions { get; } = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };
}

public sealed class CheckpointDefinition
{
    public string Id { get; init; } = string.Empty;
    public long TimestampMilliseconds { get; init; }
    public int? TimingToleranceMilliseconds { get; init; }
    public IReadOnlyList<RegionDefinition> Regions { get; init; } = [];
}

public sealed class RegionDefinition
{
    public string Id { get; init; } = string.Empty;
    public PixelRegion Rectangle { get; init; } = new();
    public IReadOnlyList<string> ExpectedText { get; init; } = [];
    public double? TextSimilarity { get; init; }
    public double? MinimumMeanConfidence { get; init; }
    public int? PerceptualHashDistance { get; init; }
    public double? Ssim { get; init; }
    public string? ReferenceImage { get; init; }
}

public sealed class PixelRegion { public int Left { get; init; } public int Top { get; init; } public int Width { get; init; } public int Height { get; init; } }
public sealed class MilestoneDefinition { public string CheckpointId { get; init; } = string.Empty; public long ExpectedTimestampMilliseconds { get; init; } }
