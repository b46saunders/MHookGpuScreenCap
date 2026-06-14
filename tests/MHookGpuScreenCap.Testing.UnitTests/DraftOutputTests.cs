using MHookGpuScreenCap.Testing.Fixtures;
using MHookGpuScreenCap.Testing.Tooling;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class DraftOutputTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"mhook-draft-{Guid.NewGuid():N}");

    [Fact]
    public void ReferenceFileName_IsDeterministicAndFilesystemSafe()
    {
        Assert.Equal("intro--line_1.png", DraftOutput.ReferenceFileName("intro", "line 1"));
    }

    [Fact]
    public void EnsureFullGenerationDestination_RejectsNonEmptyDirectory()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "existing.txt"), "owned");
        Assert.Throws<IOException>(() => DraftOutput.EnsureFullGenerationDestination(directory));
    }

    [Fact]
    public void Merge_ReplacesSelectedCheckpointAndPreservesUnrelatedDraft()
    {
        var existing = Manifest(Checkpoint("intro", 100, "old"), Checkpoint("outro", 900, "keep"));
        var generated = Manifest(Checkpoint("intro", 100, "new"));

        var merged = DraftOutput.Merge(existing, generated, ["intro"]);

        Assert.Equal(2, merged.Checkpoints.Count);
        Assert.Equal("new", merged.Checkpoints.Single(x => x.Id == "intro").Regions[0].ExpectedText[0]);
        Assert.Equal("keep", merged.Checkpoints.Single(x => x.Id == "outro").Regions[0].ExpectedText[0]);
    }

    [Fact]
    public void Manifest_SaveAndLoad_RoundTripsDraft()
    {
        var path = Path.Combine(directory, DraftOutput.ManifestFileName);
        var manifest = Manifest(Checkpoint("intro", 100, "draft"));
        manifest.Save(path);
        var loaded = FixtureManifest.Load(path);
        Assert.Equal("draft", loaded.Checkpoints[0].Regions[0].ExpectedText[0]);
    }

    private static FixtureManifest Manifest(params CheckpointDefinition[] checkpoints) => new() { SchemaVersion = 1, VideoWidth = 100, VideoHeight = 50, Checkpoints = checkpoints };
    private static CheckpointDefinition Checkpoint(string id, long timestamp, string text) => new()
    {
        Id = id,
        TimestampMilliseconds = timestamp,
        Regions = [new RegionDefinition { Id = "line", Rectangle = new PixelRegion { Width = 10, Height = 10 }, ExpectedText = [text] }]
    };

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}
