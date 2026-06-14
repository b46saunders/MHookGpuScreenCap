using MHookGpuScreenCap.Testing.Fixtures;

namespace MHookGpuScreenCap.Testing.Tooling;

public static class DraftOutput
{
    public const string ManifestFileName = "draft.expected.json";
    public const string ReferencesDirectoryName = "references";

    public static string ReferenceFileName(string checkpointId, string regionId) =>
        $"{Safe(checkpointId)}--{Safe(regionId)}.png";

    public static void EnsureFullGenerationDestination(string directory)
    {
        var fullPath = Path.GetFullPath(directory);
        if (File.Exists(fullPath)) throw new IOException($"Draft output path is a file: {fullPath}");
        if (Directory.Exists(fullPath) && Directory.EnumerateFileSystemEntries(fullPath).Any())
            throw new IOException($"Draft output directory is not empty: {fullPath}");
        Directory.CreateDirectory(fullPath);
        Directory.CreateDirectory(Path.Combine(fullPath, ReferencesDirectoryName));
    }

    public static FixtureManifest Merge(FixtureManifest? existing, FixtureManifest generated, IReadOnlyCollection<string> selectedIds)
    {
        if (existing is null || selectedIds.Count == 0) return generated;
        if (existing.SchemaVersion != generated.SchemaVersion || existing.VideoWidth != generated.VideoWidth || existing.VideoHeight != generated.VideoHeight)
            throw new InvalidDataException("Existing draft dimensions or schema do not match the generation spec.");
        var replacements = generated.Checkpoints.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
        var merged = existing.Checkpoints.Where(x => !replacements.ContainsKey(x.Id)).Concat(generated.Checkpoints)
            .OrderBy(x => x.TimestampMilliseconds).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray();
        return new FixtureManifest { SchemaVersion = generated.SchemaVersion, VideoWidth = generated.VideoWidth, VideoHeight = generated.VideoHeight, Checkpoints = merged, Milestones = existing.Milestones };
    }

    private static string Safe(string value)
    {
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var sanitized = new string(value.Select(character => invalid.Contains(character) || char.IsWhiteSpace(character) ? '_' : character).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "unnamed" : sanitized;
    }
}
