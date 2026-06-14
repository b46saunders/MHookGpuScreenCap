using System.ComponentModel;
using ScreenCapHelper.Domain;
using ScreenCapHelper.Interop;

namespace ScreenCapHelper.Monitoring;

public sealed class MonitorService
{
    private readonly IMonitorNativeApi nativeApi;

    public MonitorService()
        : this(new MonitorNativeApi())
    {
    }

    internal MonitorService(IMonitorNativeApi nativeApi)
    {
        this.nativeApi = nativeApi ?? throw new ArgumentNullException(nameof(nativeApi));
    }

    public MonitorSnapshot GetMonitorAtCursor()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Monitor discovery requires Windows.");
        }

        if (!nativeApi.TryGetCursorPosition(out NativePoint cursor, out int cursorError))
        {
            throw new Win32Exception(cursorError, "Failed to get the cursor position.");
        }

        IntPtr monitor = nativeApi.GetNearestMonitor(cursor);
        if (monitor == IntPtr.Zero)
        {
            throw new Win32Exception("Failed to resolve the monitor nearest the cursor.");
        }

        if (!nativeApi.TryGetMonitorInfo(monitor, out NativeMonitorInfo info, out int monitorError))
        {
            throw new Win32Exception(monitorError, "Failed to read monitor information.");
        }

        int dpiResult = nativeApi.GetMonitorDpi(monitor, out uint dpiX, out uint dpiY);
        if (dpiResult < 0)
        {
            throw new Win32Exception(dpiResult, "Failed to read monitor DPI.");
        }

        NativeRectangle bounds = info.MonitorBounds;
        return new MonitorSnapshot(
            info.DeviceName,
            new PhysicalBounds(
                bounds.Left,
                bounds.Top,
                checked(bounds.Right - bounds.Left),
                checked(bounds.Bottom - bounds.Top)),
            dpiX,
            dpiY);
    }
}
