using System.Runtime.InteropServices;
using System.Windows.Threading;
using ScreenCapHelper.Clipboard;
using ScreenCapHelper.Domain;

namespace ScreenCapHelper.Tests;

public sealed class ClipboardWriterTests
{
    private static readonly ClipboardRetryOptions Options = new(3, TimeSpan.FromMilliseconds(25));

    [Fact]
    public async Task WritesExactTextOnStaDispatcherThread()
    {
        Dispatcher dispatcher = StartStaDispatcher(out Thread thread);
        string? writtenText = null;
        ApartmentState? writeApartment = null;
        ClipboardWriter writer = new(
            dispatcher,
            text =>
            {
                writtenText = text;
                writeApartment = Thread.CurrentThread.GetApartmentState();
            },
            Options,
            (_, _) => ValueTask.CompletedTask);

        try
        {
            ClipboardRetryResult result = await writer.WriteTextAsync(
                "{\"x\":10,\"y\":20,\"width\":30,\"height\":40}");

            Assert.True(result.Succeeded);
            Assert.Equal(1, result.Attempts);
            Assert.Equal("{\"x\":10,\"y\":20,\"width\":30,\"height\":40}", writtenText);
            Assert.Equal(ApartmentState.STA, writeApartment);
        }
        finally
        {
            dispatcher.InvokeShutdown();
            thread.Join();
        }
    }

    [Fact]
    public async Task RetriesTransientClipboardContentionThenSucceeds()
    {
        int writes = 0;
        List<TimeSpan> delays = [];
        ClipboardWriter writer = CreateWriter(
            _ =>
            {
                writes++;
                if (writes < 3)
                {
                    throw CreateClipboardBusyException();
                }
            },
            (delay, _) =>
            {
                delays.Add(delay);
                return ValueTask.CompletedTask;
            });

        ClipboardRetryResult result = await writer.WriteTextAsync("selection-json");

        Assert.True(result.Succeeded);
        Assert.Equal(3, result.Attempts);
        Assert.Equal(3, writes);
        Assert.Equal([Options.Delay, Options.Delay], delays);
    }

    [Fact]
    public async Task ReturnsFailureWhenTransientRetriesAreExhausted()
    {
        int writes = 0;
        ClipboardWriter writer = CreateWriter(_ =>
        {
            writes++;
            throw CreateClipboardBusyException();
        });

        ClipboardRetryResult result = await writer.WriteTextAsync("selection-json");

        Assert.False(result.Succeeded);
        Assert.Equal(3, result.Attempts);
        Assert.Equal(3, writes);
        Assert.Equal(ClipboardWriter.ClipboardCannotOpenHResult, result.LastException?.HResult);
    }

    [Fact]
    public async Task ReturnsFailureWithoutRetryingNonTransientException()
    {
        int writes = 0;
        InvalidOperationException expected = new("failed");
        ClipboardWriter writer = CreateWriter(_ =>
        {
            writes++;
            throw expected;
        });

        ClipboardRetryResult result = await writer.WriteTextAsync("selection-json");

        Assert.False(result.Succeeded);
        Assert.Equal(1, result.Attempts);
        Assert.Equal(1, writes);
        Assert.Same(expected, result.LastException);
    }

    [Fact]
    public void TransientClassificationRequiresClipboardCannotOpenHResult()
    {
        Assert.True(ClipboardWriter.IsTransientClipboardException(CreateClipboardBusyException()));
        Assert.False(ClipboardWriter.IsTransientClipboardException(new ExternalException()));
        Assert.False(ClipboardWriter.IsTransientClipboardException(new InvalidOperationException()));
    }

    private static ClipboardWriter CreateWriter(
        Action<string> setText,
        Func<TimeSpan, CancellationToken, ValueTask>? delayAsync = null)
    {
        return new ClipboardWriter(
            Dispatcher.CurrentDispatcher,
            setText,
            Options,
            delayAsync ?? ((_, _) => ValueTask.CompletedTask));
    }

    private static ExternalException CreateClipboardBusyException()
    {
        return new ExternalException("Clipboard is busy.", ClipboardWriter.ClipboardCannotOpenHResult);
    }

    private static Dispatcher StartStaDispatcher(out Thread thread)
    {
        TaskCompletionSource<Dispatcher> dispatcherSource = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        thread = new Thread(() =>
        {
            dispatcherSource.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return dispatcherSource.Task.GetAwaiter().GetResult();
    }
}
