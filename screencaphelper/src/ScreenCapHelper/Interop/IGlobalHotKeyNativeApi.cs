namespace ScreenCapHelper.Interop;

internal interface IGlobalHotKeyNativeApi
{
    HotKeyNativeCallResult RegisterHotKey(
        IntPtr window,
        int id,
        uint modifiers,
        uint virtualKey);

    HotKeyNativeCallResult UnregisterHotKey(IntPtr window, int id);
}
