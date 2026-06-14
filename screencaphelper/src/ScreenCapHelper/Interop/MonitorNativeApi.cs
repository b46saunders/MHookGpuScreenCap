using System.Runtime.InteropServices;

namespace ScreenCapHelper.Interop;

internal sealed class MonitorNativeApi : IMonitorNativeApi
{
    public bool TryGetCursorPosition(out NativePoint point, out int errorCode)
    {
        bool succeeded = NativeMethods.GetCursorPos(out point);
        errorCode = succeeded ? 0 : Marshal.GetLastWin32Error();
        return succeeded;
    }

    public IntPtr GetNearestMonitor(NativePoint point)
    {
        return NativeMethods.MonitorFromPoint(point, NativeMethods.MonitorDefaultToNearest);
    }

    public bool TryGetMonitorInfo(IntPtr monitor, out NativeMonitorInfo info, out int errorCode)
    {
        info = new NativeMonitorInfo
        {
            Size = (uint)Marshal.SizeOf<NativeMonitorInfo>(),
            DeviceName = string.Empty,
        };

        bool succeeded = NativeMethods.GetMonitorInfo(monitor, ref info);
        errorCode = succeeded ? 0 : Marshal.GetLastWin32Error();
        return succeeded;
    }

    public int GetMonitorDpi(IntPtr monitor, out uint dpiX, out uint dpiY)
    {
        return NativeMethods.GetDpiForMonitor(monitor, MonitorDpiType.Effective, out dpiX, out dpiY);
    }
}
