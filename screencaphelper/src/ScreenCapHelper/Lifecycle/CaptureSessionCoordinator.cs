namespace ScreenCapHelper.Lifecycle;

internal sealed class CaptureSessionCoordinator(Action verifyAccess)
{
    private readonly Action verifyAccess = verifyAccess ?? throw new ArgumentNullException(nameof(verifyAccess));

    internal ApplicationSessionState State { get; private set; } = ApplicationSessionState.Starting;

    internal void CompleteStartup()
    {
        VerifyState(ApplicationSessionState.Starting);
        State = ApplicationSessionState.Idle;
    }

    internal bool TryBeginCapture()
    {
        verifyAccess();
        if (State != ApplicationSessionState.Idle)
        {
            return false;
        }

        State = ApplicationSessionState.Capturing;
        return true;
    }

    internal void CompleteCapture(Action cleanup)
    {
        ArgumentNullException.ThrowIfNull(cleanup);
        VerifyState(ApplicationSessionState.Capturing);
        cleanup();
        State = ApplicationSessionState.Idle;
    }

    internal void BeginErrorReport()
    {
        VerifyState(ApplicationSessionState.Capturing);
        State = ApplicationSessionState.ReportingError;
    }

    internal void CompleteErrorReport(Action cleanup)
    {
        ArgumentNullException.ThrowIfNull(cleanup);
        VerifyState(ApplicationSessionState.ReportingError);
        cleanup();
        State = ApplicationSessionState.Idle;
    }

    internal bool BeginExit()
    {
        verifyAccess();
        if (State == ApplicationSessionState.Exiting)
        {
            return false;
        }

        State = ApplicationSessionState.Exiting;
        return true;
    }

    private void VerifyState(ApplicationSessionState expected)
    {
        verifyAccess();
        if (State != expected)
        {
            throw new InvalidOperationException($"Expected application state {expected}, but found {State}.");
        }
    }
}
