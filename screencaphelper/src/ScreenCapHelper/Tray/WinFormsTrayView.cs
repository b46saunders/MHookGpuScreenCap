using System.Drawing;
using System.Windows.Forms;

namespace ScreenCapHelper.Tray;

internal sealed class WinFormsTrayView : ITrayView
{
    internal const string CaptureText = "Capture";
    internal const string CaptureShortcutText = "Ctrl+Alt+P";
    internal const string RetryHotKeyText = "Retry Hotkey";
    internal const string ExitText = "Exit";
    private const int InformationBalloonDurationMilliseconds = 3000;

    private readonly NotifyIcon notifyIcon;
    private readonly ContextMenuStrip contextMenu;
    private readonly ToolStripMenuItem captureItem;
    private readonly ToolStripMenuItem retryHotKeyItem;
    private readonly DeferredMenuCommand captureCommand = new();
    private readonly Icon icon;
    private bool disposed;

    internal WinFormsTrayView(Icon icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        this.icon = icon;

        captureItem = new ToolStripMenuItem(CaptureText)
        {
            ShortcutKeyDisplayString = CaptureShortcutText,
        };
        retryHotKeyItem = new ToolStripMenuItem(RetryHotKeyText);
        ToolStripMenuItem exitItem = new(ExitText);
        contextMenu = new ContextMenuStrip();
        contextMenu.Items.AddRange(
            [captureItem, retryHotKeyItem, new ToolStripSeparator(), exitItem]);

        captureItem.Click += HandleCaptureClick;
        retryHotKeyItem.Click += HandleRetryHotKeyClick;
        exitItem.Click += HandleExitClick;
        contextMenu.Opened += HandleMenuOpened;
        contextMenu.Closed += HandleMenuClosed;

        notifyIcon = new NotifyIcon
        {
            ContextMenuStrip = contextMenu,
            Icon = icon,
            Text = TrayPresentationController.HealthyToolTip,
            Visible = true,
        };
    }

    public event Action? CaptureRequested;

    public event Action? RetryHotKeyRequested;

    public event Action? ExitRequested;

    public bool CaptureEnabled
    {
        get => captureItem.Enabled;
        set => captureItem.Enabled = value;
    }

    public bool RetryHotKeyEnabled
    {
        get => retryHotKeyItem.Enabled;
        set => retryHotKeyItem.Enabled = value;
    }

    public bool IsMenuOpen { get; private set; }

    public string ToolTipText
    {
        get => notifyIcon.Text;
        set => notifyIcon.Text = value;
    }

    public void ShowInformation(string text)
    {
        notifyIcon.ShowBalloonTip(
            InformationBalloonDurationMilliseconds,
            "ScreenCapHelper",
            text,
            ToolTipIcon.Info);
    }

    public void RestoreAfterShellRestart()
    {
        notifyIcon.Visible = false;
        notifyIcon.Visible = true;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        notifyIcon.Visible = false;
        notifyIcon.Dispose();
        contextMenu.Dispose();
        icon.Dispose();
    }

    private void HandleCaptureClick(object? sender, EventArgs e)
    {
        captureCommand.Request();
    }

    private void HandleRetryHotKeyClick(object? sender, EventArgs e)
    {
        RetryHotKeyRequested?.Invoke();
    }

    private void HandleExitClick(object? sender, EventArgs e)
    {
        ExitRequested?.Invoke();
    }

    private void HandleMenuOpened(object? sender, EventArgs e)
    {
        IsMenuOpen = true;
    }

    private void HandleMenuClosed(object? sender, ToolStripDropDownClosedEventArgs e)
    {
        IsMenuOpen = false;
        captureCommand.MenuClosed(() => CaptureRequested?.Invoke());
    }
}
