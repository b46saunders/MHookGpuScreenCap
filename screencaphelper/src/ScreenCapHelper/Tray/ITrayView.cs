namespace ScreenCapHelper.Tray;

internal interface ITrayView : IDisposable
{
    event Action? CaptureRequested;

    event Action? RetryHotKeyRequested;

    event Action? ExitRequested;

    bool CaptureEnabled { get; set; }

    bool RetryHotKeyEnabled { get; set; }

    bool IsMenuOpen { get; }

    string ToolTipText { get; set; }

    void ShowInformation(string text);

    void RestoreAfterShellRestart();
}
