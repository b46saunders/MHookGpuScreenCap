using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tests;

public sealed class CaptureFailureControllerTests
{
    [Fact]
    public void CaptureStartFailureNotifiesCleansAndReturnsIdle()
    {
        CaptureSessionCoordinator sessions = StartedCapturingSession();
        List<string> events = [];
        FakeErrorDialog dialog = new();
        CaptureFailureController controller = CreateController(sessions, events, dialog);

        controller.RecoverCaptureStartFailure();

        Assert.Equal(["balloon", "cleanup", "state:Idle"], events);
        Assert.Equal(ApplicationSessionState.Idle, sessions.State);
    }

    [Fact]
    public void ClipboardFailureRemainsBusyThroughDialogAndCleanup()
    {
        CaptureSessionCoordinator sessions = StartedCapturingSession();
        List<string> events = [];
        FakeErrorDialog dialog = new()
        {
            OnShow = () =>
            {
                events.Add($"dialog:{sessions.State}");
                Assert.False(sessions.TryBeginCapture());
            },
        };
        CaptureFailureController controller = CreateController(sessions, events, dialog);

        controller.ReportClipboardFailure("failed JSON: {\"x\":1}");

        Assert.Equal(
            ["state:ReportingError", "cleanup", "dialog:ReportingError", "state:Idle"],
            events);
        Assert.Equal("failed JSON: {\"x\":1}", dialog.Message);
        Assert.Equal(1, dialog.ShowCalls);
        Assert.Equal(ApplicationSessionState.Idle, sessions.State);
    }

    [Fact]
    public void ExitWhileClipboardDialogIsOpenDoesNotReturnIdle()
    {
        CaptureSessionCoordinator sessions = StartedCapturingSession();
        List<string> events = [];
        FakeErrorDialog dialog = new()
        {
            OnShow = () => Assert.True(sessions.BeginExit()),
        };
        CaptureFailureController controller = CreateController(sessions, events, dialog);

        controller.ReportClipboardFailure("uncopied JSON");

        Assert.Equal(ApplicationSessionState.Exiting, sessions.State);
        Assert.DoesNotContain("state:Idle", events);
        Assert.False(sessions.TryBeginCapture());
    }

    [Fact]
    public void DialogFailureIsLoggedAndStillReturnsIdle()
    {
        CaptureSessionCoordinator sessions = StartedCapturingSession();
        List<string> events = [];
        FakeErrorDialog dialog = new()
        {
            OnShow = () => throw new InvalidOperationException("dialog failed"),
        };
        CaptureFailureController controller = CreateController(sessions, events, dialog);

        controller.ReportClipboardFailure("uncopied JSON");

        Assert.Contains("logged:Clipboard failure dialog could not be displayed:dialog failed", events);
        Assert.Equal(ApplicationSessionState.Idle, sessions.State);
    }

    private static CaptureSessionCoordinator StartedCapturingSession()
    {
        CaptureSessionCoordinator sessions = new(() => { });
        sessions.CompleteStartup();
        Assert.True(sessions.TryBeginCapture());
        Assert.True(sessions.TryClaimCaptureTerminal());
        return sessions;
    }

    private static CaptureFailureController CreateController(
        CaptureSessionCoordinator sessions,
        List<string> events,
        FakeErrorDialog dialog)
    {
        return new CaptureFailureController(
            sessions,
            () => events.Add("cleanup"),
            () => events.Add($"state:{sessions.State}"),
            () => events.Add("balloon"),
            dialog,
            (exception, message) => events.Add($"logged:{message}:{exception.Message}"));
    }

    private sealed class FakeErrorDialog : IApplicationErrorDialogService
    {
        public bool IsOpen { get; private set; }

        internal int ShowCalls { get; private set; }

        internal string? Message { get; private set; }

        internal Action? OnShow { get; init; }

        public void Show(string message)
        {
            IsOpen = true;
            ShowCalls++;
            Message = message;
            OnShow?.Invoke();
            IsOpen = false;
        }

        public void Close()
        {
            IsOpen = false;
        }
    }
}
