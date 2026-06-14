using MHookGpuScreenCap.Testing.Fixtures;

namespace MHookGpuScreenCap.Testing.Validation;

public static class GenerationSpecValidator
{
    public static ValidationResult Validate(GenerationSpec spec, IReadOnlyCollection<string>? checkpointIds = null)
    {
        var errors = new List<string>();
        if (spec.SchemaVersion != 1) errors.Add($"Generation spec schemaVersion must be 1, but was {spec.SchemaVersion}.");
        if (spec.VideoWidth <= 0) errors.Add("Generation spec videoWidth must be greater than zero.");
        if (spec.VideoHeight <= 0) errors.Add("Generation spec videoHeight must be greater than zero.");
        if (spec.VideoDurationMilliseconds <= 0) errors.Add("Generation spec videoDurationMilliseconds must be greater than zero.");
        if (spec.Checkpoints.Count == 0) errors.Add("Generation spec must contain at least one checkpoint.");
        DuplicateIds(spec.Checkpoints.Select(x => x.Id), "checkpoint", errors);

        foreach (var checkpoint in spec.Checkpoints)
        {
            if (string.IsNullOrWhiteSpace(checkpoint.Id)) errors.Add("Generation checkpoint IDs are required.");
            if (checkpoint.TimestampMilliseconds < 0 || checkpoint.TimestampMilliseconds > spec.VideoDurationMilliseconds)
                errors.Add($"Checkpoint '{checkpoint.Id}' timestamp must be within the video duration.");
            if (checkpoint.TimingToleranceMilliseconds is <= 0)
                errors.Add($"Checkpoint '{checkpoint.Id}' timingToleranceMilliseconds must be greater than zero when supplied.");
            if (checkpoint.Regions.Count == 0) errors.Add($"Checkpoint '{checkpoint.Id}' must contain at least one region.");
            DuplicateIds(checkpoint.Regions.Select(x => x.Id), $"region in checkpoint '{checkpoint.Id}'", errors);
            foreach (var region in checkpoint.Regions)
            {
                if (string.IsNullOrWhiteSpace(region.Id)) errors.Add($"Checkpoint '{checkpoint.Id}' contains a region without an ID.");
                var rectangle = region.Rectangle;
                if (rectangle.Left < 0 || rectangle.Top < 0 || rectangle.Width <= 0 || rectangle.Height <= 0)
                    errors.Add($"Region '{checkpoint.Id}/{region.Id}' must have non-negative coordinates and positive dimensions.");
                if (rectangle.Left + rectangle.Width > spec.VideoWidth || rectangle.Top + rectangle.Height > spec.VideoHeight)
                    errors.Add($"Region '{checkpoint.Id}/{region.Id}' lies outside the native video bounds.");
                Range(region.TextSimilarity, 0, 1, $"Region '{checkpoint.Id}/{region.Id}' textSimilarity", errors);
                Range(region.MinimumMeanConfidence, 0, 1, $"Region '{checkpoint.Id}/{region.Id}' minimumMeanConfidence", errors);
                Range(region.PerceptualHashDistance, 0, 64, $"Region '{checkpoint.Id}/{region.Id}' perceptualHashDistance", errors);
                Range(region.Ssim, 0, 1, $"Region '{checkpoint.Id}/{region.Id}' ssim", errors);
            }
        }

        if (checkpointIds is not null)
        {
            var known = spec.Checkpoints.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var id in checkpointIds.Where(id => !known.Contains(id))) errors.Add($"Unknown checkpoint ID '{id}'.");
        }

        return new ValidationResult(errors);
    }

    private static void DuplicateIds(IEnumerable<string> ids, string description, List<string> errors)
    {
        foreach (var duplicate in ids.Where(x => !string.IsNullOrWhiteSpace(x)).GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1))
            errors.Add($"Duplicate {description} ID '{duplicate.Key}'.");
    }

    private static void Range(double? value, double minimum, double maximum, string name, List<string> errors)
    {
        if (value is { } actual && (double.IsNaN(actual) || actual < minimum || actual > maximum)) errors.Add($"{name} must be between {minimum} and {maximum}.");
    }

    private static void Range(int? value, int minimum, int maximum, string name, List<string> errors)
    {
        if (value is { } actual && (actual < minimum || actual > maximum)) errors.Add($"{name} must be between {minimum} and {maximum}.");
    }
}
