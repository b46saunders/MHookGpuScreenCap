using ScreenCapHelper.Tray;

namespace ScreenCapHelper.Tests;

public sealed class DeferredMenuCommandTests
{
    [Fact]
    public void RequestedCommandExecutesOnlyAfterMenuCloses()
    {
        DeferredMenuCommand command = new();
        int executions = 0;

        command.Request();

        Assert.Equal(0, executions);
        command.MenuClosed(() => executions++);
        Assert.Equal(1, executions);
        command.MenuClosed(() => executions++);
        Assert.Equal(1, executions);
    }
}
