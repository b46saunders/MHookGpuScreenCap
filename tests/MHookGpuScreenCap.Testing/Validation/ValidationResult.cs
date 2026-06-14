namespace MHookGpuScreenCap.Testing.Validation;

public sealed record ValidationResult(IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
    public void ThrowIfInvalid() { if (!IsValid) throw new HarnessValidationException(Errors); }
}

public sealed class HarnessValidationException(IReadOnlyList<string> errors)
    : Exception($"Harness validation failed:{Environment.NewLine}- {string.Join($"{Environment.NewLine}- ", errors)}")
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
