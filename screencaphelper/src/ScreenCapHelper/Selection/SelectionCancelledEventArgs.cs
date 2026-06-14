namespace ScreenCapHelper.Selection;

public sealed class SelectionCancelledEventArgs(SelectionCancellationReason reason) : EventArgs
{
    public SelectionCancellationReason Reason { get; } = reason;
}
