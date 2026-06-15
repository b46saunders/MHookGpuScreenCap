using ScreenCapHelper.Interop;
using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tests;

public sealed class ShellMessageRegistrarTests
{
    [Fact]
    public void RegistersTheExactTaskbarCreatedBroadcastMessage()
    {
        FakeShellMessageNativeApi nativeApi = new();
        ShellMessageRegistrar registrar = new(nativeApi);

        int message = registrar.RegisterTaskbarCreated();

        Assert.Equal(0xC123, message);
        Assert.Equal(
            ShellMessageRegistrar.TaskbarCreatedMessageName,
            Assert.Single(nativeApi.MessageNames));
    }

    private sealed class FakeShellMessageNativeApi : IShellMessageNativeApi
    {
        internal List<string> MessageNames { get; } = [];

        public int RegisterWindowMessage(string messageName)
        {
            MessageNames.Add(messageName);
            return 0xC123;
        }
    }
}
