using MHookGpuScreenCap.Testing.Configuration;
using MHookGpuScreenCap.Testing.Fixtures;

namespace MHookGpuScreenCap.Testing.Validation;

public static class HarnessStaticValidator
{
    public static ValidationResult Validate(HarnessSettings settings, FixtureManifest? manifest, string settingsDirectory, bool includeFileChecks = true)
    {
        var errors = new List<string>();
        ValidateSettings(settings, settingsDirectory, includeFileChecks, errors);
        if (manifest is not null) ValidateManifest(manifest, settingsDirectory, includeFileChecks, errors);
        return new ValidationResult(errors);
    }

    public static ValidationResult ValidateDesktop(DesktopPrerequisiteSnapshot snapshot, PixelRegion playbackRectangle)
    {
        var errors = new List<string>();
        if (!snapshot.IsWindows) errors.Add("Desktop integration tests require Windows.");
        if (!snapshot.IsInteractiveSession) errors.Add("An interactive, unlocked desktop session is required.");
        if (!snapshot.HasHardwareDxgiOutput) errors.Add("A hardware GPU with an available DXGI output is required.");
        if (!snapshot.IsSdr) errors.Add("The selected display output must use SDR; HDR is not supported by the initial harness.");
        if (playbackRectangle.Width <= 0 || playbackRectangle.Height <= 0) errors.Add("The playback rectangle must have positive dimensions.");
        if (!Contains(snapshot.OutputBounds, playbackRectangle)) errors.Add("The native playback rectangle must fit entirely within the selected DXGI output.");
        return new ValidationResult(errors);
    }

    private static void ValidateSettings(HarnessSettings settings, string baseDirectory, bool checkFiles, List<string> errors)
    {
        RequiredFile(settings.Ocr.ModelPath, "Ocr.ModelPath", baseDirectory, checkFiles, errors);
        RequiredFile(settings.Ocr.DictPath, "Ocr.DictPath", baseDirectory, checkFiles, errors);
        RequiredFile(settings.Assets.VideoPath, "Assets.VideoPath", baseDirectory, checkFiles, errors);
        RequiredFile(settings.Assets.ManifestPath, "Assets.ManifestPath", baseDirectory, checkFiles, errors);
        Range(settings.Ocr.MaxThreads, 1, 256, "Ocr.MaxThreads", errors);
        Range(settings.Thresholds.TextSimilarity, 0, 1, "Thresholds.TextSimilarity", errors);
        Range(settings.Thresholds.PerceptualHashDistance, 0, 64, "Thresholds.PerceptualHashDistance", errors);
        Range(settings.Thresholds.Ssim, 0, 1, "Thresholds.Ssim", errors);
        Positive(settings.Thresholds.PipelineLatencyMilliseconds, "Thresholds.PipelineLatencyMilliseconds", errors);
        Positive(settings.Thresholds.ContinuousPollMilliseconds, "Thresholds.ContinuousPollMilliseconds", errors);
        Positive(settings.Thresholds.TransitionToleranceMilliseconds, "Thresholds.TransitionToleranceMilliseconds", errors);
        Positive(settings.Timeouts.HostStartupMilliseconds, "Timeouts.HostStartupMilliseconds", errors);
        Positive(settings.Timeouts.MediaReadyMilliseconds, "Timeouts.MediaReadyMilliseconds", errors);
        Positive(settings.Timeouts.SeekRenderMilliseconds, "Timeouts.SeekRenderMilliseconds", errors);
        Positive(settings.Timeouts.FrameAcquisitionMilliseconds, "Timeouts.FrameAcquisitionMilliseconds", errors);
        Positive(settings.Timeouts.OcrMilliseconds, "Timeouts.OcrMilliseconds", errors);
        Positive(settings.Timeouts.CleanupMilliseconds, "Timeouts.CleanupMilliseconds", errors);
    }

    private static void ValidateManifest(FixtureManifest manifest, string baseDirectory, bool checkFiles, List<string> errors)
    {
        if (manifest.SchemaVersion != 1) errors.Add($"Manifest schemaVersion must be 1, but was {manifest.SchemaVersion}.");
        Positive(manifest.VideoWidth, "Manifest.VideoWidth", errors);
        Positive(manifest.VideoHeight, "Manifest.VideoHeight", errors);
        DuplicateIds(manifest.Checkpoints.Select(x => x.Id), "checkpoint", errors);

        foreach (var checkpoint in manifest.Checkpoints)
        {
            if (string.IsNullOrWhiteSpace(checkpoint.Id)) errors.Add("Checkpoint IDs are required.");
            if (checkpoint.TimestampMilliseconds < 0) errors.Add($"Checkpoint '{checkpoint.Id}' has a negative timestamp.");
            DuplicateIds(checkpoint.Regions.Select(x => x.Id), $"region in checkpoint '{checkpoint.Id}'", errors);
            foreach (var region in checkpoint.Regions)
            {
                if (string.IsNullOrWhiteSpace(region.Id)) errors.Add($"Checkpoint '{checkpoint.Id}' contains a region without an ID.");
                var rectangle = region.Rectangle;
                if (rectangle.Left < 0 || rectangle.Top < 0 || rectangle.Width <= 0 || rectangle.Height <= 0) errors.Add($"Region '{checkpoint.Id}/{region.Id}' must have non-negative coordinates and positive dimensions.");
                if (rectangle.Left + rectangle.Width > manifest.VideoWidth || rectangle.Top + rectangle.Height > manifest.VideoHeight) errors.Add($"Region '{checkpoint.Id}/{region.Id}' lies outside the native video bounds.");
                if (region.TextSimilarity is { } similarity) Range(similarity, 0, 1, $"Region '{checkpoint.Id}/{region.Id}' textSimilarity", errors);
                if (region.MinimumMeanConfidence is { } confidence) Range(confidence, 0, 1, $"Region '{checkpoint.Id}/{region.Id}' minimumMeanConfidence", errors);
                if (region.PerceptualHashDistance is { } hashDistance) Range(hashDistance, 0, 64, $"Region '{checkpoint.Id}/{region.Id}' perceptualHashDistance", errors);
                if (region.Ssim is { } ssim) Range(ssim, 0, 1, $"Region '{checkpoint.Id}/{region.Id}' ssim", errors);
                if (checkFiles && !string.IsNullOrWhiteSpace(region.ReferenceImage) && !File.Exists(Resolve(baseDirectory, region.ReferenceImage))) errors.Add($"Reference image for region '{checkpoint.Id}/{region.Id}' does not exist: {Resolve(baseDirectory, region.ReferenceImage)}");
            }
        }

        var checkpointIds = manifest.Checkpoints.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var milestone in manifest.Milestones.Where(x => !checkpointIds.Contains(x.CheckpointId))) errors.Add($"Milestone references unknown checkpoint '{milestone.CheckpointId}'.");
    }

    private static void RequiredFile(string path, string name, string baseDirectory, bool checkFiles, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(path)) errors.Add($"{name} is required.");
        else if (checkFiles && !File.Exists(Resolve(baseDirectory, path))) errors.Add($"{name} does not exist: {Resolve(baseDirectory, path)}");
    }

    private static string Resolve(string baseDirectory, string path) => Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path));
    private static void Positive(int value, string name, List<string> errors) { if (value <= 0) errors.Add($"{name} must be greater than zero."); }
    private static void Range(int value, int minimum, int maximum, string name, List<string> errors) { if (value < minimum || value > maximum) errors.Add($"{name} must be between {minimum} and {maximum}."); }
    private static void Range(double value, double minimum, double maximum, string name, List<string> errors) { if (double.IsNaN(value) || value < minimum || value > maximum) errors.Add($"{name} must be between {minimum} and {maximum}."); }
    private static void DuplicateIds(IEnumerable<string> ids, string description, List<string> errors)
    {
        foreach (var duplicate in ids.Where(x => !string.IsNullOrWhiteSpace(x)).GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1)) errors.Add($"Duplicate {description} ID '{duplicate.Key}'.");
    }

    private static bool Contains(PixelRegion outer, PixelRegion inner) =>
        inner.Left >= outer.Left && inner.Top >= outer.Top &&
        inner.Left + inner.Width <= outer.Left + outer.Width &&
        inner.Top + inner.Height <= outer.Top + outer.Height;
}

public sealed record DesktopPrerequisiteSnapshot(bool IsWindows, bool IsInteractiveSession, bool HasHardwareDxgiOutput, bool IsSdr, PixelRegion OutputBounds);
