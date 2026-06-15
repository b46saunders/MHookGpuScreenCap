namespace ScreenCapHelper.Lifecycle;

internal sealed class CaptureSessionCoordinator(Action verifyAccess)
{
    private readonly Action verifyAccess = verifyAccess ?? throw new ArgumentNullException(nameof(verifyAccess));
    private bool terminalClaimed;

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
        terminalClaimed = false;
        return true;
    }

    internal bool TryClaimCaptureTerminal()
    {
        verifyAccess();
        if (State != ApplicationSessionState.Capturing || terminalClaimed)
        {
            return false;
        }

        terminalClaimed = true;
        return true;
    }

    internal bool TryCompleteCapture(Action cleanup)
    {
        ArgumentNullException.ThrowIfNull(cleanup);
        verifyAccess();
        if (State != ApplicationSessionState.Capturing)
        {
            return false;
        }

        cleanup();
        if (State != ApplicationSessionState.Capturing)
        {
            return false;
        }

        State = ApplicationSessionState.Idle;
        terminalClaimed = false;
        return true;
    }

    internal bool TryBeginErrorReport()
    {
        verifyAccess();
        if (State != ApplicationSessionState.Capturing)
        {
            return false;
        }

        State = ApplicationSessionState.ReportingError;
        return true;
    }

    internal bool TryCompleteErrorReport(Action cleanup)
    {
        ArgumentNullException.ThrowIfNull(cleanup);
        verifyAccess();
        if (State != ApplicationSessionState.ReportingError)
        {
            return false;
        }

        cleanup();
        if (State != ApplicationSessionState.ReportingError)
        {
            return false;
        }

        State = ApplicationSessionState.Idle;
        terminalClaimed = false;
        return true;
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
