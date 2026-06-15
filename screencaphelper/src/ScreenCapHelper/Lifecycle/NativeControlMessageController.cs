namespace ScreenCapHelper.Lifecycle;

internal sealed class NativeControlMessageController(
    Func<bool> isHotKeyRegistered,
    Func<bool> canRequestCapture,
    Action<Action> dispatch,
    Action requestCapture,
    Action requestSessionShutdown,
    int taskbarCreatedMessage = 0,
    Action? restoreTrayIcon = null)
{
    internal const int WindowMessageHotKey = 0x0312;
    internal const int WindowMessageQueryEndSession = 0x0011;
    internal const int WindowMessageEndSession = 0x0016;

    private readonly Func<bool> isHotKeyRegistered = isHotKeyRegistered
        ?? throw new ArgumentNullException(nameof(isHotKeyRegistered));
    private readonly Func<bool> canRequestCapture = canRequestCapture
        ?? throw new ArgumentNullException(nameof(canRequestCapture));
    private readonly Action<Action> dispatch = dispatch
        ?? throw new ArgumentNullException(nameof(dispatch));
    private readonly Action requestCapture = requestCapture
        ?? throw new ArgumentNullException(nameof(requestCapture));
    private readonly Action requestSessionShutdown = requestSessionShutdown
        ?? throw new ArgumentNullException(nameof(requestSessionShutdown));
    private readonly int taskbarCreatedMessage = taskbarCreatedMessage;
    private readonly Action restoreTrayIcon = restoreTrayIcon ?? (() => { });

    internal IntPtr ProcessMessage(
        int message,
        IntPtr wParam,
        ref bool handled)
    {
        if (message == WindowMessageHotKey)
        {
            if (wParam.ToInt32() != GlobalHotKeyService.HotKeyId || !isHotKeyRegistered())
            {
                return IntPtr.Zero;
            }

            handled = true;
            if (!canRequestCapture())
            {
                return IntPtr.Zero;
            }

            dispatch(requestCapture);
            return IntPtr.Zero;
        }

        if (message == WindowMessageQueryEndSession)
        {
            handled = true;
            return new IntPtr(1);
        }

        if (message == WindowMessageEndSession && wParam != IntPtr.Zero)
        {
            handled = true;
            dispatch(requestSessionShutdown);
        }

        if (taskbarCreatedMessage != 0 && message == taskbarCreatedMessage)
        {
            handled = true;
            dispatch(restoreTrayIcon);
        }

        return IntPtr.Zero;
    }
}
