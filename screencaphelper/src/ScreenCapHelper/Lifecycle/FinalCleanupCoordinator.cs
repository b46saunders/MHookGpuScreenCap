namespace ScreenCapHelper.Lifecycle;

internal sealed class FinalCleanupCoordinator(Action<Exception, string> reportFailure)
{
    private readonly Action<Exception, string> reportFailure = reportFailure
        ?? throw new ArgumentNullException(nameof(reportFailure));
    private int completed;

    internal bool Run(params FinalCleanupStep[] steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (Interlocked.Exchange(ref completed, 1) != 0)
        {
            return false;
        }
        foreach (FinalCleanupStep step in steps)
        {
            try
            {
                step.Action();
            }
            catch (Exception exception)
            {
                reportFailure(exception, step.FailureMessage);
            }
        }

        return true;
    }
}

internal readonly record struct FinalCleanupStep(string FailureMessage, Action Action);
