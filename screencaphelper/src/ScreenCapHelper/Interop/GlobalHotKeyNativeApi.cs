using System.Runtime.InteropServices;

namespace ScreenCapHelper.Interop;

internal sealed class GlobalHotKeyNativeApi : IGlobalHotKeyNativeApi
{
    public HotKeyNativeCallResult RegisterHotKey(
        IntPtr window,
        int id,
        uint modifiers,
        uint virtualKey)
    {
        return NativeMethods.RegisterHotKey(window, id, modifiers, virtualKey)
            ? HotKeyNativeCallResult.Success
            : new HotKeyNativeCallResult(false, Marshal.GetLastWin32Error());
    }

    public HotKeyNativeCallResult UnregisterHotKey(IntPtr window, int id)
    {
        return NativeMethods.UnregisterHotKey(window, id)
            ? HotKeyNativeCallResult.Success
            : new HotKeyNativeCallResult(false, Marshal.GetLastWin32Error());
    }
}
