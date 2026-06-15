using System.Windows.Forms;
using ScreenCapHelper.Interop;
using ScreenCapHelper.Lifecycle;
using ScreenCapHelper.Tray;

namespace ScreenCapHelper.Tests;

public sealed class TrayPresentationControllerTests
{
    [Fact]
    public void StartupKeepsCaptureAndRetryDisabledWithoutNotification()
    {
        FakeTrayView view = new();
        ApplicationSessionState state = ApplicationSessionState.Starting;
        using TrayPresentationController controller = CreateController(view, () => state);

        Assert.False(view.CaptureEnabled);
        Assert.False(view.RetryHotKeyEnabled);
        Assert.Equal(TrayPresentationController.HealthyToolTip, view.ToolTipText);
        Assert.Empty(view.Notifications);
    }

    [Fact]
    public void InitialFailureKeepsTrayCaptureUsableAndEnablesRetry()
    {
        FakeTrayView view = new();
        using TrayPresentationController controller = CreateController(
            view,
            () => ApplicationSessionState.Idle);

        controller.CompleteInitialization(new HotKeyNativeCallResult(false, 1409));

        Assert.True(view.CaptureEnabled);
        Assert.True(view.RetryHotKeyEnabled);
        Assert.Equal(TrayPresentationController.UnavailableToolTip, view.ToolTipText);
        Assert.Equal(
            TrayPresentationController.InitialFailureNotification,
            Assert.Single(view.Notifications));
    }

    [Fact]
    public void HealthyInitializationHasNoStartupBalloon()
    {
        FakeTrayView view = new();
        using TrayPresentationController controller = CreateController(
            view,
            () => ApplicationSessionState.Idle);

        controller.CompleteInitialization(HotKeyNativeCallResult.Success);

        Assert.True(view.CaptureEnabled);
        Assert.False(view.RetryHotKeyEnabled);
        Assert.Equal(TrayPresentationController.HealthyToolTip, view.ToolTipText);
        Assert.Empty(view.Notifications);
    }

    [Fact]
    public void BusyStateDisablesCaptureButLeavesExitWired()
    {
        FakeTrayView view = new();
        ApplicationSessionState state = ApplicationSessionState.Idle;
        int exits = 0;
        using TrayPresentationController controller = CreateController(
            view,
            () => state,
            requestExit: () => exits++);
        controller.CompleteInitialization(HotKeyNativeCallResult.Success);

        state = ApplicationSessionState.Capturing;
        controller.SessionStateChanged();
        view.RaiseExitRequested();

        Assert.False(view.CaptureEnabled);
        Assert.Equal(1, exits);
    }

    [Fact]
    public void CaptureRequestIsAdmittedOnlyWhenPresentationIsEnabled()
    {
        FakeTrayView view = new();
        ApplicationSessionState state = ApplicationSessionState.Starting;
        int captures = 0;
        using TrayPresentationController controller = CreateController(
            view,
            () => state,
            requestCapture: () => captures++);

        view.RaiseCaptureRequested();
        state = ApplicationSessionState.Idle;
        controller.CompleteInitialization(HotKeyNativeCallResult.Success);
        view.RaiseCaptureRequested();
        state = ApplicationSessionState.Capturing;
        controller.SessionStateChanged();
        view.RaiseCaptureRequested();

        Assert.Equal(1, captures);
    }

    [Fact]
    public void SuccessfulRetryRestoresHealthyPresentationAndNotifies()
    {
        FakeTrayView view = new();
        int retries = 0;
        using TrayPresentationController controller = CreateController(
            view,
            () => ApplicationSessionState.Idle,
            retry: () =>
            {
                retries++;
                return HotKeyNativeCallResult.Success;
            });
        controller.CompleteInitialization(new HotKeyNativeCallResult(false, 1409));

        view.RaiseRetryRequested();
        view.RaiseRetryRequested();

        Assert.Equal(1, retries);
        Assert.False(view.RetryHotKeyEnabled);
        Assert.Equal(TrayPresentationController.HealthyToolTip, view.ToolTipText);
        Assert.Equal(
            TrayPresentationController.RetrySuccessNotification,
            view.Notifications[^1]);
    }

    [Fact]
    public void FailedRetryRemainsUnavailableAndCanNotifyAgain()
    {
        FakeTrayView view = new();
        using TrayPresentationController controller = CreateController(
            view,
            () => ApplicationSessionState.Idle,
            retry: () => new HotKeyNativeCallResult(false, 1409));
        controller.CompleteInitialization(new HotKeyNativeCallResult(false, 1409));

        view.RaiseRetryRequested();

        Assert.True(view.RetryHotKeyEnabled);
        Assert.Equal(TrayPresentationController.UnavailableToolTip, view.ToolTipText);
        Assert.Equal(
            TrayPresentationController.RetryFailureNotification,
            view.Notifications[^1]);
    }

    [Fact]
    public void ShellRestartDelegatesTrayRestoration()
    {
        FakeTrayView view = new();
        using TrayPresentationController controller = CreateController(
            view,
            () => ApplicationSessionState.Idle);

        controller.RestoreAfterShellRestart();

        Assert.Equal(1, view.RestoreCalls);
    }

    [Fact]
    public void CaptureStartFailureUsesOneInformationalBalloon()
    {
        FakeTrayView view = new();
        using TrayPresentationController controller = CreateController(
            view,
            () => ApplicationSessionState.Capturing);

        controller.ShowCaptureStartFailure();

        Assert.Equal(
            TrayPresentationController.CaptureStartFailureNotification,
            Assert.Single(view.Notifications));
    }

    [Theory]
    [InlineData(MouseButtons.Left, 1, false)]
    [InlineData(MouseButtons.Left, 2, false)]
    [InlineData(MouseButtons.Right, 1, true)]
    [InlineData(MouseButtons.Right, 2, false)]
    public void ActivationPolicyAllowsOnlyTheStandardSingleRightClick(
        MouseButtons button,
        int clicks,
        bool expected)
    {
        Assert.Equal(expected, TrayActivationPolicy.UsesDefaultContextMenu(button, clicks));
    }

    [Fact]
    public void MenuDefinitionIsStable()
    {
        Assert.Equal("Capture", WinFormsTrayView.CaptureText);
        Assert.Equal("Ctrl+Alt+P", WinFormsTrayView.CaptureShortcutText);
        Assert.Equal("Retry Hotkey", WinFormsTrayView.RetryHotKeyText);
        Assert.Equal("Exit", WinFormsTrayView.ExitText);
    }

    private static TrayPresentationController CreateController(
        FakeTrayView view,
        Func<ApplicationSessionState> getState,
        Action? requestCapture = null,
        Func<HotKeyNativeCallResult>? retry = null,
        Action? requestExit = null)
    {
        return new TrayPresentationController(
            view,
            getState,
            requestCapture ?? (() => { }),
            retry ?? (() => HotKeyNativeCallResult.Success),
            requestExit ?? (() => { }));
    }

    private sealed class FakeTrayView : ITrayView
    {
        public event Action? CaptureRequested;

        public event Action? RetryHotKeyRequested;

        public event Action? ExitRequested;

        public bool CaptureEnabled { get; set; }

        public bool RetryHotKeyEnabled { get; set; }

        public bool IsMenuOpen { get; set; }

        public string ToolTipText { get; set; } = string.Empty;

        internal List<string> Notifications { get; } = [];

        internal int RestoreCalls { get; private set; }

        public void ShowInformation(string text) => Notifications.Add(text);

        public void RestoreAfterShellRestart() => RestoreCalls++;

        public void Dispose()
        {
        }

        internal void RaiseCaptureRequested() => CaptureRequested?.Invoke();

        internal void RaiseRetryRequested() => RetryHotKeyRequested?.Invoke();

        internal void RaiseExitRequested() => ExitRequested?.Invoke();
    }
}
