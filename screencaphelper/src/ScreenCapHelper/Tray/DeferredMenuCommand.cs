namespace ScreenCapHelper.Tray;

internal sealed class DeferredMenuCommand
{
    private bool pending;

    internal void Request()
    {
        pending = true;
    }

    internal void MenuClosed(Action execute)
    {
        ArgumentNullException.ThrowIfNull(execute);
        if (!pending)
        {
            return;
        }

        pending = false;
        execute();
    }
}
