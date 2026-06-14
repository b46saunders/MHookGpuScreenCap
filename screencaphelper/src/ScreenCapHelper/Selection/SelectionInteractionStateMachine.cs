using ScreenCapHelper.Domain;

namespace ScreenCapHelper.Selection;

internal enum SelectionInteractionState
{
    Idle,
    Dragging,
    Completed,
}

internal readonly record struct SelectionTermination(
    SelectionResult? Selection,
    SelectionCancellationReason? CancellationReason)
{
    internal static SelectionTermination Completed(SelectionResult selection) => new(selection, null);

    internal static SelectionTermination Cancelled(SelectionCancellationReason reason) => new(null, reason);
}

internal sealed class SelectionInteractionStateMachine(PhysicalBounds monitorBounds)
{
    private SelectionPoint start;

    internal SelectionInteractionState State { get; private set; }

    internal bool TryBegin(SelectionPoint point)
    {
        if (State != SelectionInteractionState.Idle)
        {
            return false;
        }

        start = SelectionGeometry.ClampToBounds(point, monitorBounds);
        State = SelectionInteractionState.Dragging;
        return true;
    }

    internal SelectionResult? Update(SelectionPoint point)
    {
        if (State != SelectionInteractionState.Dragging)
        {
            return null;
        }

        return SelectionGeometry.TryCreateMonitorLocalSelection(start, point, monitorBounds, out SelectionResult selection)
            ? selection
            : null;
    }

    internal SelectionTermination? Complete(SelectionPoint point)
    {
        if (State != SelectionInteractionState.Dragging)
        {
            return null;
        }

        State = SelectionInteractionState.Completed;
        return SelectionGeometry.TryCreateMonitorLocalSelection(start, point, monitorBounds, out SelectionResult selection)
            ? SelectionTermination.Completed(selection)
            : SelectionTermination.Cancelled(SelectionCancellationReason.ZeroArea);
    }

    internal SelectionTermination? Cancel(SelectionCancellationReason reason)
    {
        if (State == SelectionInteractionState.Completed)
        {
            return null;
        }

        State = SelectionInteractionState.Completed;
        return SelectionTermination.Cancelled(reason);
    }
}
