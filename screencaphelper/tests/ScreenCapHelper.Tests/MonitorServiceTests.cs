using System.ComponentModel;
using ScreenCapHelper.Domain;
using ScreenCapHelper.Interop;
using ScreenCapHelper.Monitoring;

namespace ScreenCapHelper.Tests;

public sealed class MonitorServiceTests
{
    [Fact]
    public void ReturnsPhysicalBoundsIdentityAndDpiFromNativeApi()
    {
        FakeMonitorNativeApi nativeApi = new()
        {
            Cursor = new NativePoint(-100, 50),
            Monitor = new IntPtr(42),
            MonitorInfo = CreateMonitorInfo("DISPLAY-TEST", new NativeRectangle(-1920, 0, 0, 1080)),
            DpiX = 120,
            DpiY = 144,
        };

        MonitorSnapshot result = new MonitorService(nativeApi).GetMonitorAtCursor();

        Assert.Equal("DISPLAY-TEST", result.DeviceName);
        Assert.Equal(new PhysicalBounds(-1920, 0, 1920, 1080), result.Bounds);
        Assert.Equal((uint)120, result.DpiX);
        Assert.Equal((uint)144, result.DpiY);
        Assert.Equal(new NativePoint(-100, 50), nativeApi.RequestedPoint);
        Assert.Equal(new IntPtr(42), nativeApi.RequestedMonitor);
    }

    [Fact]
    public void ThrowsWin32ExceptionWhenCursorLookupFails()
    {
        FakeMonitorNativeApi nativeApi = new() { CursorError = 5 };

        Win32Exception exception = Assert.Throws<Win32Exception>(
            () => new MonitorService(nativeApi).GetMonitorAtCursor());

        Assert.Equal(5, exception.NativeErrorCode);
    }

    [Fact]
    public void ThrowsWhenMonitorHandleIsMissing()
    {
        FakeMonitorNativeApi nativeApi = new()
        {
            Cursor = new NativePoint(10, 20),
            Monitor = IntPtr.Zero,
        };

        Assert.Throws<Win32Exception>(() => new MonitorService(nativeApi).GetMonitorAtCursor());
    }

    [Fact]
    public void ThrowsWin32ExceptionWhenMonitorInfoLookupFails()
    {
        FakeMonitorNativeApi nativeApi = new()
        {
            Cursor = new NativePoint(10, 20),
            Monitor = new IntPtr(42),
            MonitorError = 87,
        };

        Win32Exception exception = Assert.Throws<Win32Exception>(
            () => new MonitorService(nativeApi).GetMonitorAtCursor());

        Assert.Equal(87, exception.NativeErrorCode);
    }

    [Fact]
    public void ThrowsWin32ExceptionWhenDpiLookupFails()
    {
        const int failureHResult = unchecked((int)0x80004005);
        FakeMonitorNativeApi nativeApi = new()
        {
            Cursor = new NativePoint(10, 20),
            Monitor = new IntPtr(42),
            MonitorInfo = CreateMonitorInfo("DISPLAY-TEST", new NativeRectangle(0, 0, 1920, 1080)),
            DpiResult = failureHResult,
        };

        Win32Exception exception = Assert.Throws<Win32Exception>(
            () => new MonitorService(nativeApi).GetMonitorAtCursor());

        Assert.Equal(failureHResult, exception.NativeErrorCode);
    }

    private static NativeMonitorInfo CreateMonitorInfo(string deviceName, NativeRectangle bounds)
    {
        return new NativeMonitorInfo
        {
            MonitorBounds = bounds,
            DeviceName = deviceName,
        };
    }

    private sealed class FakeMonitorNativeApi : IMonitorNativeApi
    {
        public NativePoint Cursor { get; init; }

        public int CursorError { get; init; }

        public IntPtr Monitor { get; init; } = new(1);

        public NativeMonitorInfo MonitorInfo { get; init; }

        public int MonitorError { get; init; }

        public int DpiResult { get; init; }

        public uint DpiX { get; init; } = 96;

        public uint DpiY { get; init; } = 96;

        public NativePoint RequestedPoint { get; private set; }

        public IntPtr RequestedMonitor { get; private set; }

        public bool TryGetCursorPosition(out NativePoint point, out int errorCode)
        {
            point = Cursor;
            errorCode = CursorError;
            return CursorError == 0;
        }

        public IntPtr GetNearestMonitor(NativePoint point)
        {
            RequestedPoint = point;
            return Monitor;
        }

        public bool TryGetMonitorInfo(IntPtr monitor, out NativeMonitorInfo info, out int errorCode)
        {
            RequestedMonitor = monitor;
            info = MonitorInfo;
            errorCode = MonitorError;
            return MonitorError == 0;
        }

        public int GetMonitorDpi(IntPtr monitor, out uint dpiX, out uint dpiY)
        {
            RequestedMonitor = monitor;
            dpiX = DpiX;
            dpiY = DpiY;
            return DpiResult;
        }
    }
}
