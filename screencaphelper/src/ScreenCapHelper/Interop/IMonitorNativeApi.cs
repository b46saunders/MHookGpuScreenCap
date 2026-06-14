namespace ScreenCapHelper.Interop;

internal interface IMonitorNativeApi
{
    bool TryGetCursorPosition(out NativePoint point, out int errorCode);

    IntPtr GetNearestMonitor(NativePoint point);

    bool TryGetMonitorInfo(IntPtr monitor, out NativeMonitorInfo info, out int errorCode);

    int GetMonitorDpi(IntPtr monitor, out uint dpiX, out uint dpiY);
}
