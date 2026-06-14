using ScreenCapHelper.Domain;
using ScreenCapHelper.Selection;

namespace ScreenCapHelper.Tests;

public sealed class SelectionInteractionStateMachineTests
{
    private static readonly PhysicalBounds Monitor = new(-100, 50, 200, 100);

    [Fact]
    public void DragUpdatesAndCompletesWithMonitorLocalSelection()
    {
        SelectionInteractionStateMachine machine = new(Monitor);

        Assert.True(machine.TryBegin(new SelectionPoint(-80, 60)));
        Assert.Equal(new SelectionResult(20, 10, 50, 40), machine.Update(new SelectionPoint(-30, 100)));

        SelectionTermination termination = Assert.NotNull(machine.Complete(new SelectionPoint(-30, 100)));
        Assert.Equal(new SelectionResult(20, 10, 50, 40), termination.Selection);
        Assert.Null(termination.CancellationReason);
        Assert.Equal(SelectionInteractionState.Completed, machine.State);
    }

    [Theory]
    [InlineData(-80, 60, -30, 100, 20, 10, 50, 40)]
    [InlineData(-30, 60, -80, 100, 20, 10, 50, 40)]
    [InlineData(-80, 100, -30, 60, 20, 10, 50, 40)]
    [InlineData(-30, 100, -80, 60, 20, 10, 50, 40)]
    public void CompleteNormalizesEveryDragDirection(
        int startX,
        int startY,
        int endX,
        int endY,
        int expectedX,
        int expectedY,
        int expectedWidth,
        int expectedHeight)
    {
        SelectionInteractionStateMachine machine = new(Monitor);
        machine.TryBegin(new SelectionPoint(startX, startY));

        SelectionTermination termination = Assert.NotNull(machine.Complete(new SelectionPoint(endX, endY)));

        Assert.Equal(new SelectionResult(expectedX, expectedY, expectedWidth, expectedHeight), termination.Selection);
    }

    [Fact]
    public void UpdateAndCompleteClampEndpointWithoutChangingStart()
    {
        SelectionInteractionStateMachine machine = new(Monitor);
        machine.TryBegin(new SelectionPoint(-50, 100));

        Assert.Equal(new SelectionResult(50, 0, 150, 50), machine.Update(new SelectionPoint(500, -500)));
        Assert.Equal(
            new SelectionResult(0, 50, 50, 50),
            Assert.NotNull(machine.Complete(new SelectionPoint(-500, 500))).Selection);
    }

    [Theory]
    [InlineData(-50, 100)]
    [InlineData(-40, 90)]
    public void ZeroAreaCompletionCancels(int endX, int endY)
    {
        SelectionInteractionStateMachine machine = new(Monitor);
        machine.TryBegin(new SelectionPoint(-50, 90));

        SelectionTermination termination = Assert.NotNull(machine.Complete(new SelectionPoint(endX, endY)));

        Assert.Null(termination.Selection);
        Assert.Equal(SelectionCancellationReason.ZeroArea, termination.CancellationReason);
    }

    [Fact]
    public void MinimumOneByOneSelectionCompletes()
    {
        SelectionInteractionStateMachine machine = new(Monitor);
        machine.TryBegin(new SelectionPoint(-50, 90));

        SelectionTermination termination = Assert.NotNull(machine.Complete(new SelectionPoint(-49, 91)));

        Assert.Equal(new SelectionResult(50, 40, 1, 1), termination.Selection);
    }

    [Fact]
    public void CancellationIsTerminalAndReportedOnce()
    {
        SelectionInteractionStateMachine machine = new(Monitor);

        SelectionTermination first = Assert.NotNull(machine.Cancel(SelectionCancellationReason.Escape));

        Assert.Equal(SelectionCancellationReason.Escape, first.CancellationReason);
        Assert.Null(machine.Cancel(SelectionCancellationReason.FocusLost));
        Assert.False(machine.TryBegin(new SelectionPoint(-50, 90)));
        Assert.Null(machine.Complete(new SelectionPoint(-40, 100)));
    }

    [Fact]
    public void ExpectedCaptureReleaseAfterCompletionCannotCancel()
    {
        SelectionInteractionStateMachine machine = new(Monitor);
        machine.TryBegin(new SelectionPoint(-50, 90));
        Assert.NotNull(machine.Complete(new SelectionPoint(-40, 100)));

        Assert.Null(machine.Cancel(SelectionCancellationReason.MouseCaptureLost));
    }

    [Fact]
    public void MovementAndCompletionBeforeDragAreIgnored()
    {
        SelectionInteractionStateMachine machine = new(Monitor);

        Assert.Null(machine.Update(new SelectionPoint(-50, 90)));
        Assert.Null(machine.Complete(new SelectionPoint(-40, 100)));
        Assert.Equal(SelectionInteractionState.Idle, machine.State);
    }
}
