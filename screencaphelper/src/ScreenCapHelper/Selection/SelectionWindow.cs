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
    private readonly SelectionInteractionStateMachine interaction;

    public SelectionWindow(MonitorSnapshot monitor)
    {
        this.monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
        overlay = new SelectionOverlay(monitor.DpiTransform);
        interaction = new SelectionInteractionStateMachine(monitor.Bounds);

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

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);

        if (!interaction.TryBegin(ToPhysicalPoint(e.GetPosition(this))))
        {
            return;
        }

        e.Handled = true;
        if (!CaptureMouse())
        {
            Finish(interaction.Cancel(SelectionCancellationReason.MouseCaptureLost));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (interaction.State == SelectionInteractionState.Dragging)
        {
            UpdateSelectionPreview(interaction.Update(ToPhysicalPoint(e.GetPosition(this))));
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);

        if (interaction.State != SelectionInteractionState.Dragging)
        {
            return;
        }

        e.Handled = true;
        SelectionTermination? termination = interaction.Complete(ToPhysicalPoint(e.GetPosition(this)));
        ReleaseMouseCapture();
        Finish(termination);
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        e.Handled = true;
        Cancel(SelectionCancellationReason.RightClick);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Cancel(SelectionCancellationReason.Escape);
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        Cancel(SelectionCancellationReason.Deactivated);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        Cancel(SelectionCancellationReason.FocusLost);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);

        if (interaction.State == SelectionInteractionState.Dragging)
        {
            Finish(interaction.Cancel(SelectionCancellationReason.MouseCaptureLost));
        }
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

    private SelectionPoint ToPhysicalPoint(Point point)
    {
        int localX = ToPhysicalAxis(point.X, monitor.Bounds.Width, monitor.DpiTransform.DipToPhysicalX);
        int localY = ToPhysicalAxis(point.Y, monitor.Bounds.Height, monitor.DpiTransform.DipToPhysicalY);
        return new SelectionPoint(
            checked(monitor.Bounds.X + localX),
            checked(monitor.Bounds.Y + localY));
    }

    internal static int ToPhysicalAxis(
        double position,
        int physicalExtent,
        Func<double, int> dipToPhysical)
    {
        int physicalPosition = dipToPhysical(position);
        return physicalPosition >= physicalExtent - 1 ? physicalExtent : physicalPosition;
    }

    private void Cancel(SelectionCancellationReason reason)
    {
        SelectionTermination? termination = interaction.Cancel(reason);
        if (termination is null)
        {
            return;
        }

        ReleaseMouseCapture();
        Finish(termination);
    }

    private void Finish(SelectionTermination? termination)
    {
        if (termination is not SelectionTermination value)
        {
            return;
        }

        if (value.Selection is SelectionResult selection)
        {
            RaiseSelectionCompleted(selection);
            return;
        }

        RaiseSelectionCancelled(value.CancellationReason ?? SelectionCancellationReason.Unspecified);
    }
}
