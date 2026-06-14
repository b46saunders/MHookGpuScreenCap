using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ScreenCapHelper.Domain;
using ScreenCapHelper.Interop;
using ScreenCapHelper.Monitoring;

namespace ScreenCapHelper.Selection;

public sealed class SelectionWindow : Window
{
    private readonly MonitorSnapshot monitor;
    private readonly SelectionOverlay overlay;

    public SelectionWindow(MonitorSnapshot monitor)
    {
        this.monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
        overlay = new SelectionOverlay(monitor.DpiTransform);

        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Cursor = Cursors.Cross;
        Focusable = true;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStyle = WindowStyle.None;
        Width = monitor.DpiTransform.PhysicalToDipX(monitor.Bounds.Width);
        Height = monitor.DpiTransform.PhysicalToDipY(monitor.Bounds.Height);
        Content = overlay;

        SourceInitialized += HandleSourceInitialized;
    }

    public event EventHandler<SelectionCompletedEventArgs>? SelectionCompleted;

    public event EventHandler<SelectionCancelledEventArgs>? SelectionCancelled;

    public void UpdateSelectionPreview(SelectionResult? selection)
    {
        overlay.UpdateSelection(selection);
    }

    internal void RaiseSelectionCompleted(SelectionResult selection)
    {
        SelectionCompleted?.Invoke(this, new SelectionCompletedEventArgs(selection));
    }

    internal void RaiseSelectionCancelled(SelectionCancellationReason reason)
    {
        SelectionCancelled?.Invoke(this, new SelectionCancelledEventArgs(reason));
    }

    private void HandleSourceInitialized(object? sender, EventArgs e)
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        bool positioned = NativeMethods.SetWindowPos(
            handle,
            NativeMethods.HwndTopmost,
            monitor.Bounds.X,
            monitor.Bounds.Y,
            monitor.Bounds.Width,
            monitor.Bounds.Height,
            NativeMethods.SetWindowPositionShowWindow);

        if (!positioned)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to position the selection overlay.");
        }
    }
}
