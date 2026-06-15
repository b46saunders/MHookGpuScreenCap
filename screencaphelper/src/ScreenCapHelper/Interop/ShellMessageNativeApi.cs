using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ScreenCapHelper.Interop;

internal sealed class ShellMessageNativeApi : IShellMessageNativeApi
{
    public int RegisterWindowMessage(string messageName)
    {
        uint message = NativeMethods.RegisterWindowMessage(messageName);
        if (message == 0)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to register {messageName}.");
        }

        return checked((int)message);
    }
}
