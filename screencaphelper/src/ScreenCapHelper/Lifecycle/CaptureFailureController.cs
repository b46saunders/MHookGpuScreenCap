namespace ScreenCapHelper.Lifecycle;

internal sealed class CaptureFailureController(
    CaptureSessionCoordinator sessions,
    Action cleanupCapture,
    Action sessionStateChanged,
    Action showStartFailureNotification,
    IApplicationErrorDialogService errorDialog,
    Action<Exception, string> reportFailure)
{
    private readonly CaptureSessionCoordinator sessions = sessions
        ?? throw new ArgumentNullException(nameof(sessions));
    private readonly Action cleanupCapture = cleanupCapture
        ?? throw new ArgumentNullException(nameof(cleanupCapture));
    private readonly Action sessionStateChanged = sessionStateChanged
        ?? throw new ArgumentNullException(nameof(sessionStateChanged));
    private readonly Action showStartFailureNotification = showStartFailureNotification
        ?? throw new ArgumentNullException(nameof(showStartFailureNotification));
    private readonly IApplicationErrorDialogService errorDialog = errorDialog
        ?? throw new ArgumentNullException(nameof(errorDialog));
    private readonly Action<Exception, string> reportFailure = reportFailure
        ?? throw new ArgumentNullException(nameof(reportFailure));

    internal void RecoverCaptureStartFailure()
    {
        try
        {
            showStartFailureNotification();
        }
        catch (Exception exception)
        {
            reportFailure(exception, "Capture-start notification failed");
        }

        if (sessions.TryCompleteCapture(cleanupCapture))
        {
            sessionStateChanged();
        }
    }

    internal void ReportClipboardFailure(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!sessions.TryBeginErrorReport())
        {
            return;
        }

        sessionStateChanged();
        cleanupCapture();

        try
        {
            errorDialog.Show(message);
        }
        catch (Exception exception)
        {
            reportFailure(exception, "Clipboard failure dialog could not be displayed");
        }
        finally
        {
            if (sessions.TryCompleteErrorReport(() => { }))
            {
                sessionStateChanged();
            }
        }
    }
}

internal interface IApplicationErrorDialogService
{
    bool IsOpen { get; }

    void Show(string message);

    void Close();
}
