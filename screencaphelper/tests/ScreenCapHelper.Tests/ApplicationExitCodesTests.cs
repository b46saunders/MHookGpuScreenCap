using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tests;

public sealed class ApplicationExitCodesTests
{
    [Fact]
    public void ResidentExitCodesRemainStable()
    {
        Assert.Equal(0, ApplicationExitCodes.Normal);
        Assert.Equal(2, ApplicationExitCodes.DuplicateInstance);
        Assert.Equal(3, ApplicationExitCodes.FatalFailure);
    }
}
