using ScreenCapHelper.Interop;

namespace ScreenCapHelper.Tests;

public sealed class NativeControlMessageWindowTests
{
    private const int VisibleWindowStyle = 0x10000000;

    [Fact]
    public void ControlWindowConfigurationHasNoVisibleShellPresence()
    {
        System.Windows.Interop.HwndSourceParameters parameters =
            NativeControlMessageWindow.CreateParameters();

        Assert.Equal(IntPtr.Zero, parameters.ParentWindow);
        Assert.Equal(0, parameters.WindowStyle & VisibleWindowStyle);
        Assert.Equal(
            NativeControlMessageWindow.ToolWindowExtendedStyle |
            NativeControlMessageWindow.NoActivateExtendedStyle,
            parameters.ExtendedWindowStyle);
        Assert.Equal(0, parameters.Width);
        Assert.Equal(0, parameters.Height);
    }

    [Fact]
    public void DisposeRemovesTheHookAndDisposesTheNativeSourceOnlyOnce()
    {
        FakeNativeControlWindowSource source = new();
        System.Windows.Interop.HwndSourceHook hook =
            (IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled) => IntPtr.Zero;
        NativeControlMessageWindow window = new(hook, source);

        window.Dispose();
        window.Dispose();

        Assert.Equal(1, source.AddHookCalls);
        Assert.Equal(1, source.RemoveHookCalls);
        Assert.Equal(1, source.DisposeCalls);
    }

    private sealed class FakeNativeControlWindowSource : INativeControlWindowSource
    {
        public IntPtr Handle => new(123);

        internal int AddHookCalls { get; private set; }

        internal int RemoveHookCalls { get; private set; }

        internal int DisposeCalls { get; private set; }

        public void AddHook(System.Windows.Interop.HwndSourceHook hook)
        {
            AddHookCalls++;
        }

        public void RemoveHook(System.Windows.Interop.HwndSourceHook hook)
        {
            RemoveHookCalls++;
        }

        public void Dispose()
        {
            DisposeCalls++;
        }
    }
}
