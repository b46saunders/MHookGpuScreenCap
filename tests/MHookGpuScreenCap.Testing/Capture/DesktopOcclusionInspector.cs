using System.Runtime.InteropServices;
using System.Text;
using MHookGpuScreenCap.Contracts;

namespace MHookGpuScreenCap.Testing.Capture;

public sealed record OverlappingWindow(uint ProcessId, string Title, PixelRectangle Rectangle);

public static class DesktopOcclusionInspector
{
    public static IReadOnlyList<OverlappingWindow> FindOverlaps(PixelRectangle target, int ignoredProcessId)
    {
        if (!OperatingSystem.IsWindows()) return [];
        var overlaps = new List<OverlappingWindow>();
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || IsIconic(window) || !GetWindowRect(window, out var rectangle)) return true;
            GetWindowThreadProcessId(window, out var processId);
            if (processId == ignoredProcessId) return false;
            var candidate = new PixelRectangle(rectangle.Left, rectangle.Top, rectangle.Right - rectangle.Left, rectangle.Bottom - rectangle.Top);
            if (candidate.Width <= 1 || candidate.Height <= 1 || !Intersects(target, candidate)) return true;
            var title = new StringBuilder(256);
            GetWindowText(window, title, title.Capacity);
            overlaps.Add(new OverlappingWindow(processId, title.ToString(), candidate));
            return true;
        }, IntPtr.Zero);
        return overlaps;
    }

    public static bool Intersects(PixelRectangle first, PixelRectangle second) =>
        first.Left < second.Left + second.Width && first.Left + first.Width > second.Left &&
        first.Top < second.Top + second.Height && first.Top + first.Height > second.Top;

    private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRectangle rectangle);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, StringBuilder text, int maximumCount);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectangle { public int Left; public int Top; public int Right; public int Bottom; }
}
