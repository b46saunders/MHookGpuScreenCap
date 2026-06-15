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
    private bool sessionCleanupClose;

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

    internal void CloseForSessionCleanup()
    {
        sessionCleanupClose = true;
        Close();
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

        if (!interaction.TryBegin(GetMessagePhysicalPoint()))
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
            UpdateSelectionPreview(interaction.Update(GetMessagePhysicalPoint()));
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
        SelectionTermination? termination = interaction.Complete(GetMessagePhysicalPoint());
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

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (e.SystemKey == Key.F4 && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
        {
            e.Handled = true;
            Cancel(SelectionCancellationReason.AltF4);
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (sessionCleanupClose)
        {
            return;
        }

        e.Cancel = true;
        SelectionTermination? termination = interaction.Cancel(SelectionCancellationReason.UnexpectedClose);
        if (termination is not null)
        {
            Dispatcher.BeginInvoke(() => Finish(termination));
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

    private SelectionPoint GetMessagePhysicalPoint()
    {
        uint packedPosition = NativeMethods.GetMessagePos();
        int screenX = unchecked((short)(packedPosition & 0xFFFF));
        int screenY = unchecked((short)(packedPosition >> 16));

        int localX = ToPhysicalAxis(
            screenX - monitor.Bounds.X,
            monitor.Bounds.Width,
            static value => checked((int)Math.Round(value, MidpointRounding.AwayFromZero)));
        int localY = ToPhysicalAxis(
            screenY - monitor.Bounds.Y,
            monitor.Bounds.Height,
            static value => checked((int)Math.Round(value, MidpointRounding.AwayFromZero)));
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
