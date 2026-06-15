using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tests;

public sealed class FinalCleanupCoordinatorTests
{
    [Fact]
    public void CleanupRunsInOrderOnceAndContinuesAfterFailures()
    {
        List<string> events = [];
        FinalCleanupCoordinator cleanup = new(
            (exception, message) => events.Add($"logged:{message}:{exception.Message}"));

        Assert.True(cleanup.Run(
            new FinalCleanupStep("cancel", () => events.Add("cancel")),
            new FinalCleanupStep("dialog", () => throw new InvalidOperationException("close failed")),
            new FinalCleanupStep("hotkey", () => events.Add("hotkey")),
            new FinalCleanupStep("tray", () => events.Add("tray")),
            new FinalCleanupStep("message", () => events.Add("message")),
            new FinalCleanupStep("logging", () => events.Add("logging")),
            new FinalCleanupStep("mutex", () => events.Add("mutex"))));
        Assert.False(cleanup.Run(new FinalCleanupStep("again", () => events.Add("again"))));

        Assert.Equal(
            ["cancel", "logged:dialog:close failed", "hotkey", "tray", "message", "logging", "mutex"],
            events);
    }

    [Theory]
    [InlineData((int)ApplicationSessionState.Idle)]
    [InlineData((int)ApplicationSessionState.Capturing)]
    [InlineData((int)ApplicationSessionState.ReportingError)]
    public void ExitFromEveryResidentStateIsFinal(int targetStateValue)
    {
        ApplicationSessionState targetState = (ApplicationSessionState)targetStateValue;
        CaptureSessionCoordinator sessions = new(() => { });
        sessions.CompleteStartup();
        if (targetState != ApplicationSessionState.Idle)
        {
            Assert.True(sessions.TryBeginCapture());
        }

        if (targetState == ApplicationSessionState.ReportingError)
        {
            Assert.True(sessions.TryBeginErrorReport());
        }

        FinalCleanupCoordinator cleanup = new((_, _) => { });
        Assert.True(cleanup.Run(new FinalCleanupStep("exit", () => Assert.True(sessions.BeginExit()))));

        Assert.Equal(ApplicationSessionState.Exiting, sessions.State);
        Assert.False(sessions.TryBeginCapture());
    }
}
