using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tests;

public sealed class CaptureSessionCoordinatorTests
{
    [Fact]
    public void StartupEnablesExactlyOneCaptureWithoutQueueing()
    {
        CaptureSessionCoordinator coordinator = CreateCoordinator();

        Assert.Equal(ApplicationSessionState.Starting, coordinator.State);
        Assert.False(coordinator.TryBeginCapture());

        coordinator.CompleteStartup();

        Assert.True(coordinator.TryBeginCapture());
        Assert.False(coordinator.TryBeginCapture());
        Assert.Equal(ApplicationSessionState.Capturing, coordinator.State);
    }

    [Fact]
    public void SuccessAndCancellationCanCompleteRepeatedSessionsWithoutExiting()
    {
        CaptureSessionCoordinator coordinator = CreateCoordinator();
        ApplicationTerminationGate terminationGate = new();
        coordinator.CompleteStartup();

        for (int session = 0; session < 4; session++)
        {
            Assert.True(coordinator.TryBeginCapture());
            Assert.True(coordinator.TryClaimCaptureTerminal());
            Assert.True(coordinator.TryCompleteCapture(() => { }));
            Assert.Equal(ApplicationSessionState.Idle, coordinator.State);
        }

        Assert.Null(terminationGate.SelectedExitCode);
    }

    [Fact]
    public void CleanupFinishesBeforeCaptureReturnsToIdle()
    {
        CaptureSessionCoordinator coordinator = CreateCoordinator();
        coordinator.CompleteStartup();
        Assert.True(coordinator.TryBeginCapture());
        ApplicationSessionState stateDuringCleanup = ApplicationSessionState.Starting;

        Assert.True(coordinator.TryCompleteCapture(() => stateDuringCleanup = coordinator.State));

        Assert.Equal(ApplicationSessionState.Capturing, stateDuringCleanup);
        Assert.Equal(ApplicationSessionState.Idle, coordinator.State);
    }

    [Fact]
    public void FailedCleanupDoesNotAdmitAnotherCapture()
    {
        CaptureSessionCoordinator coordinator = CreateCoordinator();
        coordinator.CompleteStartup();
        Assert.True(coordinator.TryBeginCapture());

        Assert.Throws<InvalidOperationException>(
            () => coordinator.TryCompleteCapture(() => throw new InvalidOperationException("cleanup failed")));

        Assert.Equal(ApplicationSessionState.Capturing, coordinator.State);
        Assert.False(coordinator.TryBeginCapture());
    }

    [Fact]
    public void ErrorReportingRemainsBusyUntilCleanupCompletes()
    {
        CaptureSessionCoordinator coordinator = CreateCoordinator();
        coordinator.CompleteStartup();
        Assert.True(coordinator.TryBeginCapture());

        Assert.True(coordinator.TryBeginErrorReport());

        Assert.Equal(ApplicationSessionState.ReportingError, coordinator.State);
        Assert.False(coordinator.TryBeginCapture());
        Assert.True(coordinator.TryCompleteErrorReport(
            () => Assert.Equal(ApplicationSessionState.ReportingError, coordinator.State)));
        Assert.Equal(ApplicationSessionState.Idle, coordinator.State);
    }

    [Fact]
    public void DoubleTerminalEventsAreIgnored()
    {
        CaptureSessionCoordinator coordinator = CreateCoordinator();
        coordinator.CompleteStartup();
        Assert.True(coordinator.TryBeginCapture());

        Assert.True(coordinator.TryClaimCaptureTerminal());
        Assert.False(coordinator.TryClaimCaptureTerminal());
        Assert.True(coordinator.TryCompleteCapture(() => { }));
        Assert.False(coordinator.TryCompleteCapture(() => throw new InvalidOperationException()));
    }

    [Fact]
    public void ExitDuringCompletionNeverReturnsToIdle()
    {
        CaptureSessionCoordinator coordinator = CreateCoordinator();
        coordinator.CompleteStartup();
        Assert.True(coordinator.TryBeginCapture());

        Assert.False(coordinator.TryCompleteCapture(() => Assert.True(coordinator.BeginExit())));

        Assert.Equal(ApplicationSessionState.Exiting, coordinator.State);
        Assert.False(coordinator.TryBeginCapture());
    }

    [Fact]
    public void ExitIsFinalAndIdempotent()
    {
        CaptureSessionCoordinator coordinator = CreateCoordinator();
        coordinator.CompleteStartup();

        Assert.True(coordinator.BeginExit());
        Assert.False(coordinator.BeginExit());
        Assert.False(coordinator.TryBeginCapture());
        Assert.Equal(ApplicationSessionState.Exiting, coordinator.State);
    }

    [Fact]
    public void StateChangesRequireTheOwningThread()
    {
        int ownerThread = Environment.CurrentManagedThreadId;
        CaptureSessionCoordinator coordinator = new(
            () =>
            {
                if (Environment.CurrentManagedThreadId != ownerThread)
                {
                    throw new InvalidOperationException("Wrong dispatcher thread.");
                }
            });
        Exception? exception = null;

        Thread thread = new(
            () => exception = Record.Exception(() => coordinator.CompleteStartup()));
        thread.Start();
        thread.Join();

        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(ApplicationSessionState.Starting, coordinator.State);
    }

    private static CaptureSessionCoordinator CreateCoordinator() => new(() => { });
}
