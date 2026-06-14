using ScreenCapHelper.Domain;

namespace ScreenCapHelper.Selection;

public sealed class SelectionCompletedEventArgs(SelectionResult selection) : EventArgs
{
    public SelectionResult Selection { get; } = selection;
}
