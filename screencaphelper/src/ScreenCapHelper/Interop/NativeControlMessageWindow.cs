using System.Windows.Interop;

namespace ScreenCapHelper.Interop;

internal sealed class NativeControlMessageWindow : IDisposable
{
    internal const int ToolWindowExtendedStyle = 0x00000080;
    internal const int NoActivateExtendedStyle = 0x08000000;

    private readonly HwndSourceHook hook;
    private INativeControlWindowSource? source;

    internal NativeControlMessageWindow(HwndSourceHook hook)
        : this(hook, new HwndNativeControlWindowSource(CreateParameters()))
    {
    }

    internal NativeControlMessageWindow(
        HwndSourceHook hook,
        INativeControlWindowSource source)
    {
        this.hook = hook ?? throw new ArgumentNullException(nameof(hook));
        this.source = source ?? throw new ArgumentNullException(nameof(source));

        source.AddHook(hook);
        Handle = source.Handle;

        if (Handle == IntPtr.Zero)
        {
            Dispose();
            throw new InvalidOperationException("Failed to create the native control message window.");
        }
    }

    internal IntPtr Handle { get; }

    internal static HwndSourceParameters CreateParameters()
    {
        return new HwndSourceParameters("ScreenCapHelper.ControlWindow")
        {
            ParentWindow = IntPtr.Zero,
            WindowStyle = 0,
            ExtendedWindowStyle = ToolWindowExtendedStyle | NoActivateExtendedStyle,
            Width = 0,
            Height = 0,
        };
    }

    public void Dispose()
    {
        INativeControlWindowSource? current = source;
        if (current is null)
        {
            return;
        }

        source = null;
        current.RemoveHook(hook);
        current.Dispose();
    }
}

internal interface INativeControlWindowSource : IDisposable
{
    IntPtr Handle { get; }

    void AddHook(HwndSourceHook hook);

    void RemoveHook(HwndSourceHook hook);
}

internal sealed class HwndNativeControlWindowSource : INativeControlWindowSource
{
    private readonly HwndSource source;

    internal HwndNativeControlWindowSource(HwndSourceParameters parameters)
    {
        source = new HwndSource(parameters);
    }

    public IntPtr Handle => source.Handle;

    public void AddHook(HwndSourceHook hook)
    {
        source.AddHook(hook);
    }

    public void RemoveHook(HwndSourceHook hook)
    {
        source.RemoveHook(hook);
    }

    public void Dispose()
    {
        source.Dispose();
    }
}
