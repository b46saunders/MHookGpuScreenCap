namespace ScreenCapHelper.DesktopTests.Infrastructure;

internal static class DialogProbe
{
    internal static string ReadMessage(WindowInfo dialog) => string.Join(
        Environment.NewLine,
        NativeWindows.GetChildTexts(dialog.Handle).Where(text => text != "OK"));

    internal static void Dismiss(WindowInfo dialog)
    {
        Assert.True(NativeWindows.TryActivate(dialog.Handle), "Could not activate the failure dialog.");
        NativeInput.KeyPress(0x0D);
    }
}
