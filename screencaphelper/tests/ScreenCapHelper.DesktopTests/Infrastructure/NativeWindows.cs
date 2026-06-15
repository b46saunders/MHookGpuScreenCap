using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace ScreenCapHelper.DesktopTests.Infrastructure;

internal static class NativeWindows
{
    internal static readonly IntPtr PerMonitorAwareV2 = new(-4);

    internal static void EnablePerMonitorV2()
    {
        if (!SetProcessDpiAwarenessContext(PerMonitorAwareV2))
        {
            int error = Marshal.GetLastWin32Error();
            if (error != 5)
            {
                throw new Win32Exception(error, "Could not enable Per-Monitor V2 DPI awareness.");
            }
        }

        EnsureThreadPerMonitorV2();
    }

    internal static IReadOnlyList<MonitorInfo> GetMonitors()
    {
        EnsureThreadPerMonitorV2();
        List<MonitorInfo> monitors = [];
        if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
        {
            MonitorInfoEx info = new() { Size = (uint)Marshal.SizeOf<MonitorInfoEx>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            int result = GetDpiForMonitor(monitor, 0, out uint dpiX, out uint dpiY);
            if (result < 0)
            {
                Marshal.ThrowExceptionForHR(result);
            }

            monitors.Add(new MonitorInfo(
                info.DeviceName,
                new NativeRect(info.Monitor.Left, info.Monitor.Top, info.Monitor.Right, info.Monitor.Bottom),
                dpiX,
                dpiY,
                (info.Flags & 1) != 0));
            return true;
        }, IntPtr.Zero))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return monitors;
    }

    internal static NativePoint GetCursorPosition()
    {
        EnsureThreadPerMonitorV2();
        if (!GetPhysicalCursorPos(out NativePoint point))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return point;
    }

    internal static void SetCursorPosition(int x, int y)
    {
        EnsureThreadPerMonitorV2();
        if (!SetPhysicalCursorPos(x, y))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    internal static IReadOnlyList<WindowInfo> GetTopLevelWindows(int? processId = null)
    {
        EnsureThreadPerMonitorV2();
        List<WindowInfo> windows = [];
        EnumWindows((handle, data) =>
        {
            _ = GetWindowThreadProcessId(handle, out uint ownerProcessId);
            if (processId is null || ownerProcessId == processId.Value)
            {
                StringBuilder className = new(256);
                _ = GetClassName(handle, className, className.Capacity);
                StringBuilder title = new(512);
                _ = GetWindowText(handle, title, title.Capacity);
                _ = GetWindowRect(handle, out NativeRect bounds);
                windows.Add(new WindowInfo(
                    handle,
                    (int)ownerProcessId,
                    className.ToString(),
                    title.ToString(),
                    bounds,
                    IsWindowVisible(handle)));
            }

            return true;
        }, IntPtr.Zero);
        return windows;
    }

    internal static IReadOnlyList<string> GetChildTexts(IntPtr parent)
    {
        EnsureThreadPerMonitorV2();
        List<string> values = [];
        EnumChildWindows(parent, (handle, data) =>
        {
            StringBuilder text = new(2048);
            _ = GetWindowText(handle, text, text.Capacity);
            if (text.Length > 0)
            {
                values.Add(text.ToString());
            }

            return true;
        }, IntPtr.Zero);
        return values;
    }

    internal static bool TryActivate(IntPtr handle)
    {
        _ = ShowWindow(handle, 5);
        return SetForegroundWindow(handle);
    }

    internal static IntPtr GetForeground() => GetForegroundWindow();

    private static void EnsureThreadPerMonitorV2()
    {
        if (SetThreadDpiAwarenessContext(PerMonitorAwareV2) == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not enable Per-Monitor V2 DPI awareness for the test thread.");
        }
    }

    internal static async Task WaitForForegroundAsync(IntPtr handle, TimeSpan? timeout = null)
    {
        DateTime deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(3));
        while (DateTime.UtcNow < deadline)
        {
            if (GetForegroundWindow() == handle)
            {
                return;
            }

            _ = TryActivate(handle);
            await Task.Delay(25);
        }

        throw new TimeoutException($"Window 0x{handle.ToInt64():X} did not become foreground.");
    }

    internal static string DescribeWindows(int? processId = null) => string.Join(
        Environment.NewLine,
        GetTopLevelWindows(processId).Select(window =>
            $"0x{window.Handle.ToInt64():X} pid={window.ProcessId} visible={window.Visible} class='{window.ClassName}' title='{window.Title}' bounds={window.Bounds}"));

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnum callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPhysicalCursorPos(out NativePoint point);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetPhysicalCursorPos(int x, int y);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(WindowEnum callback, IntPtr data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumChildWindows(IntPtr parent, WindowEnum callback, IntPtr data);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder className, int capacity);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, StringBuilder title, int capacity);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rectangle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private delegate bool MonitorEnum(IntPtr monitor, IntPtr hdc, IntPtr rectangle, IntPtr data);
    private delegate bool WindowEnum(IntPtr window, IntPtr data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        internal uint Size;
        internal NativeRect Monitor;
        internal NativeRect Work;
        internal uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        internal string DeviceName;
    }
}

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct NativePoint(int X, int Y);

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct NativeRect(int Left, int Top, int Right, int Bottom)
{
    internal int Width => Right - Left;
    internal int Height => Bottom - Top;
}

internal sealed record MonitorInfo(string DeviceName, NativeRect Bounds, uint DpiX, uint DpiY, bool Primary);
internal sealed record WindowInfo(IntPtr Handle, int ProcessId, string ClassName, string Title, NativeRect Bounds, bool Visible);
