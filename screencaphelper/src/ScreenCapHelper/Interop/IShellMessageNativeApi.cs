namespace ScreenCapHelper.Interop;

internal interface IShellMessageNativeApi
{
    int RegisterWindowMessage(string messageName);
}
