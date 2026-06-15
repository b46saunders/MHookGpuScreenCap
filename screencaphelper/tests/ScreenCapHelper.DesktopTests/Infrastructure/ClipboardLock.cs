using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ScreenCapHelper.DesktopTests.Infrastructure;

internal sealed class ClipboardLock : IDisposable
{
    private readonly ManualResetEventSlim acquired = new();
    private readonly ManualResetEventSlim release = new();
    private readonly Thread thread;
    private Exception? failure;
    private bool disposed;

    internal ClipboardLock()
    {
        thread = new Thread(HoldClipboard) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!acquired.Wait(TimeSpan.FromSeconds(5)))
        {
            throw new TimeoutException("Timed out acquiring the clipboard lock.");
        }

        if (failure is not null)
        {
            throw failure;
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        release.Set();
        thread.Join(TimeSpan.FromSeconds(5));
        acquired.Dispose();
        release.Dispose();
    }

    private void HoldClipboard()
    {
        if (!OpenClipboard(IntPtr.Zero))
        {
            failure = new Win32Exception(Marshal.GetLastWin32Error(), "Could not lock the clipboard.");
            acquired.Set();
            return;
        }

        acquired.Set();
        release.Wait();
        _ = CloseClipboard();
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenClipboard(IntPtr owner);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseClipboard();
}
