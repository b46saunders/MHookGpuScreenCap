using ScreenCapHelper.Interop;

namespace ScreenCapHelper.Lifecycle;

internal sealed class ShellMessageRegistrar(IShellMessageNativeApi nativeApi)
{
    internal const string TaskbarCreatedMessageName = "TaskbarCreated";

    private readonly IShellMessageNativeApi nativeApi = nativeApi
        ?? throw new ArgumentNullException(nameof(nativeApi));

    internal int RegisterTaskbarCreated() =>
        nativeApi.RegisterWindowMessage(TaskbarCreatedMessageName);
}
