using System.Runtime.InteropServices;
using MHookGpuScreenCap.Contracts;
using Vortice.DXGI;

namespace MHookGpuScreenCap.Testing.Capture;

public sealed record DesktopOutputSnapshot(
    bool IsWindows,
    bool IsInteractive,
    bool HasHardwareOutput,
    bool IsSdr,
    string AdapterName,
    string OutputName,
    PixelRectangle Bounds,
    string ColorSpace);

public static class DesktopEnvironmentInspector
{
    public static DesktopOutputSnapshot InspectFirstOutput()
    {
        if (!OperatingSystem.IsWindows()) return new(false, false, false, false, string.Empty, string.Empty, new PixelRectangle(0, 0, 0, 0), string.Empty);
        var interactive = Environment.UserInteractive && IsInputDesktopAvailable();
        global::Vortice.DXGI.DXGI.CreateDXGIFactory1<IDXGIFactory1>(out var factory).CheckError();
        using (factory)
        {
            uint index = 0;
            while (factory!.EnumAdapters1(index++, out var adapter).Success)
            {
                using (adapter)
                {
                    var description = adapter!.Description1;
                    if ((description.Flags & AdapterFlags.Software) != 0) continue;
                    if (!adapter.EnumOutputs(0, out var output).Success || output is null)
                        return new(true, interactive, false, false, description.Description, string.Empty, new PixelRectangle(0, 0, 0, 0), string.Empty);
                    using (output)
                    {
                        var outputDescription = output.Description;
                        var bounds = outputDescription.DesktopCoordinates;
                        var colorSpace = "Unknown";
                        var isSdr = true;
                        try
                        {
                            using var output6 = output.QueryInterface<IDXGIOutput6>();
                            colorSpace = output6.Description1.ColorSpace.ToString();
                            isSdr = !colorSpace.Contains("G2084", StringComparison.OrdinalIgnoreCase) &&
                                    !colorSpace.Contains("G10", StringComparison.OrdinalIgnoreCase);
                        }
                        catch (Exception) { }
                        return new(true, interactive, true, isSdr, description.Description, outputDescription.DeviceName,
                            new PixelRectangle(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top), colorSpace);
                    }
                }
            }
        }
        return new(true, interactive, false, false, string.Empty, string.Empty, new PixelRectangle(0, 0, 0, 0), string.Empty);
    }

    private static bool IsInputDesktopAvailable()
    {
        var desktop = OpenInputDesktop(0, false, 0x0100);
        if (desktop == IntPtr.Zero) return false;
        CloseDesktop(desktop);
        return true;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint desiredAccess);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseDesktop(IntPtr desktop);
}
