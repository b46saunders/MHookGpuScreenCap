using ScreenCapHelper.Domain;

namespace ScreenCapHelper.Tests;

public sealed class ClipboardRetryExecutorTests
{
    private static readonly ClipboardRetryOptions Options = new(3, TimeSpan.FromMilliseconds(25));

    [Fact]
    public async Task ReturnsImmediatelyWhenFirstWriteSucceeds()
    {
        int writes = 0;
        int delays = 0;

        ClipboardRetryResult result = await ClipboardRetryExecutor.ExecuteAsync(
            Options,
            _ =>
            {
                writes++;
                return ValueTask.CompletedTask;
            },
            (_, _) =>
            {
                delays++;
                return ValueTask.CompletedTask;
            },
            _ => true);

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.Attempts);
        Assert.Null(result.LastException);
        Assert.Equal(1, writes);
        Assert.Equal(0, delays);
    }

    [Fact]
    public async Task RetriesTransientFailuresThenSucceeds()
    {
        int writes = 0;
        List<TimeSpan> delays = [];

        ClipboardRetryResult result = await ClipboardRetryExecutor.ExecuteAsync(
            Options,
            _ =>
            {
                writes++;
                return writes < 3
                    ? ValueTask.FromException(new ClipboardBusyException())
                    : ValueTask.CompletedTask;
            },
            (delay, _) =>
            {
                delays.Add(delay);
                return ValueTask.CompletedTask;
            },
            exception => exception is ClipboardBusyException);

        Assert.True(result.Succeeded);
        Assert.Equal(3, result.Attempts);
        Assert.Equal(3, writes);
        Assert.Equal([Options.Delay, Options.Delay], delays);
    }

    [Fact]
    public async Task ReturnsLastExceptionWhenRetriesAreExhausted()
    {
        int writes = 0;
        int delays = 0;

        ClipboardRetryResult result = await ClipboardRetryExecutor.ExecuteAsync(
            Options,
            _ =>
            {
                writes++;
                return ValueTask.FromException(new ClipboardBusyException());
            },
            (_, _) =>
            {
                delays++;
                return ValueTask.CompletedTask;
            },
            exception => exception is ClipboardBusyException);

        Assert.False(result.Succeeded);
        Assert.Equal(3, result.Attempts);
        Assert.IsType<ClipboardBusyException>(result.LastException);
        Assert.Equal(3, writes);
        Assert.Equal(2, delays);
    }

    [Fact]
    public async Task DoesNotCatchNonTransientFailure()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await ClipboardRetryExecutor.ExecuteAsync(
                Options,
                _ => ValueTask.FromException(new InvalidOperationException()),
                (_, _) => ValueTask.CompletedTask,
                exception => exception is ClipboardBusyException));
    }

    private sealed class ClipboardBusyException : Exception;
}
