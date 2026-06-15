using System.Windows.Forms;

namespace ScreenCapHelper.Tray;

internal static class TrayActivationPolicy
{
    internal static bool UsesDefaultContextMenu(MouseButtons button, int clicks) =>
        button == MouseButtons.Right && clicks == 1;
}
