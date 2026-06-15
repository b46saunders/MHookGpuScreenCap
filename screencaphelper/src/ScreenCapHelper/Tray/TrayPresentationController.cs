using ScreenCapHelper.Interop;
using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tray;

internal sealed class TrayPresentationController : IDisposable
{
    internal const string HealthyToolTip = "ScreenCapHelper - Ctrl+Alt+P to capture";
    internal const string UnavailableToolTip = "ScreenCapHelper - hotkey unavailable";
    internal const string InitialFailureNotification =
        "Ctrl+Alt+P could not be registered. Use Capture from the tray menu or retry the hotkey.";
    internal const string RetrySuccessNotification = "Ctrl+Alt+P is now active";
    internal const string RetryFailureNotification =
        "Ctrl+Alt+P is still unavailable. Tray Capture remains available.";
    internal const string CaptureStartFailureNotification =
        "Could not start screen selection. ScreenCapHelper is still running.";

    private readonly ITrayView view;
    private readonly Func<ApplicationSessionState> getSessionState;
    private readonly Action requestCapture;
    private readonly Func<HotKeyNativeCallResult> retryHotKey;
    private readonly Action requestExit;
    private bool initializationComplete;
    private bool hotKeyAvailable;
    private bool disposed;

    internal TrayPresentationController(
        ITrayView view,
        Func<ApplicationSessionState> getSessionState,
        Action requestCapture,
        Func<HotKeyNativeCallResult> retryHotKey,
        Action requestExit)
    {
        this.view = view ?? throw new ArgumentNullException(nameof(view));
        this.getSessionState = getSessionState ?? throw new ArgumentNullException(nameof(getSessionState));
        this.requestCapture = requestCapture ?? throw new ArgumentNullException(nameof(requestCapture));
        this.retryHotKey = retryHotKey ?? throw new ArgumentNullException(nameof(retryHotKey));
        this.requestExit = requestExit ?? throw new ArgumentNullException(nameof(requestExit));

        view.CaptureRequested += HandleCaptureRequested;
        view.RetryHotKeyRequested += HandleRetryHotKeyRequested;
        view.ExitRequested += HandleExitRequested;
        view.ToolTipText = HealthyToolTip;
        UpdateMenuState();
    }

    internal bool IsMenuOpen => view.IsMenuOpen;

    internal void CompleteInitialization(HotKeyNativeCallResult registration)
    {
        initializationComplete = true;
        hotKeyAvailable = registration.Succeeded;
        UpdatePresentation();

        if (!registration.Succeeded)
        {
            view.ShowInformation(InitialFailureNotification);
        }
    }

    internal void SessionStateChanged()
    {
        UpdateMenuState();
    }

    internal void RestoreAfterShellRestart()
    {
        view.RestoreAfterShellRestart();
    }

    internal void ShowCaptureStartFailure()
    {
        view.ShowInformation(CaptureStartFailureNotification);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        view.CaptureRequested -= HandleCaptureRequested;
        view.RetryHotKeyRequested -= HandleRetryHotKeyRequested;
        view.ExitRequested -= HandleExitRequested;
        view.Dispose();
    }

    private void HandleCaptureRequested()
    {
        if (CanCapture())
        {
            requestCapture();
        }
    }

    private void HandleRetryHotKeyRequested()
    {
        if (!initializationComplete || hotKeyAvailable)
        {
            return;
        }

        HotKeyNativeCallResult result = retryHotKey();
        hotKeyAvailable = result.Succeeded;
        UpdatePresentation();
        view.ShowInformation(result.Succeeded
            ? RetrySuccessNotification
            : RetryFailureNotification);
    }

    private void HandleExitRequested()
    {
        requestExit();
    }

    private void UpdatePresentation()
    {
        view.ToolTipText = hotKeyAvailable ? HealthyToolTip : UnavailableToolTip;
        view.RetryHotKeyEnabled = initializationComplete && !hotKeyAvailable;
        UpdateMenuState();
    }

    private void UpdateMenuState()
    {
        view.CaptureEnabled = CanCapture();
    }

    private bool CanCapture() =>
        initializationComplete && getSessionState() == ApplicationSessionState.Idle;
}
