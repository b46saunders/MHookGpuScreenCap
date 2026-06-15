namespace ScreenCapHelper.Interop;

internal readonly record struct HotKeyNativeCallResult(bool Succeeded, int ErrorCode)
{
    internal static HotKeyNativeCallResult Success => new(true, 0);
}
