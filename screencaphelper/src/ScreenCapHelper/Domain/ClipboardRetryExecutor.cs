namespace ScreenCapHelper.Domain;

public static class ClipboardRetryExecutor
{
    public static async ValueTask<ClipboardRetryResult> ExecuteAsync(
        ClipboardRetryOptions options,
        Func<CancellationToken, ValueTask> writeAsync,
        Func<TimeSpan, CancellationToken, ValueTask> delayAsync,
        Func<Exception, bool> isTransient,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(writeAsync);
        ArgumentNullException.ThrowIfNull(delayAsync);
        ArgumentNullException.ThrowIfNull(isTransient);

        for (int attempt = 1; attempt <= options.MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await writeAsync(cancellationToken);
                return new ClipboardRetryResult(true, attempt, null);
            }
            catch (Exception exception) when (isTransient(exception))
            {
                if (attempt == options.MaxAttempts)
                {
                    return new ClipboardRetryResult(false, attempt, exception);
                }

                await delayAsync(options.Delay, cancellationToken);
            }
        }

        throw new InvalidOperationException("The retry loop terminated unexpectedly.");
    }
}
