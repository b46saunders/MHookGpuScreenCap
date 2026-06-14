namespace ScreenCapHelper.Domain;

public sealed record ClipboardRetryOptions
{
    public ClipboardRetryOptions(int maxAttempts, TimeSpan delay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);

        MaxAttempts = maxAttempts;
        Delay = delay;
    }

    public int MaxAttempts { get; }

    public TimeSpan Delay { get; }
}
