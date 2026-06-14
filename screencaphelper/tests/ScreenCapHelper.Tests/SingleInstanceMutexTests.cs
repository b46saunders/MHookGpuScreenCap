using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tests;

public sealed class SingleInstanceMutexTests
{
    [Fact]
    public void ContendingThreadIsRejectedAndMutexCanBeReacquiredAfterDisposal()
    {
        string name = $"Local\\ScreenCapHelper.Tests.{Guid.NewGuid():N}";
        using SingleInstanceMutex first = Assert.IsType<SingleInstanceMutex>(
            SingleInstanceMutex.TryAcquire(name));
        SingleInstanceMutex? contender = null;

        Thread thread = new(() => contender = SingleInstanceMutex.TryAcquire(name));
        thread.Start();
        thread.Join();

        Assert.Null(contender);
        first.Dispose();

        using SingleInstanceMutex reacquired = Assert.IsType<SingleInstanceMutex>(
            SingleInstanceMutex.TryAcquire(name));
    }
}
