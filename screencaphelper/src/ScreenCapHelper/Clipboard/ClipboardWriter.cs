using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using ScreenCapHelper.Domain;
using Serilog;

namespace ScreenCapHelper.Clipboard;

public sealed class ClipboardWriter
{
    internal const int ClipboardCannotOpenHResult = unchecked((int)0x800401D0);

    private static readonly ClipboardRetryOptions DefaultRetryOptions =
        new(5, TimeSpan.FromMilliseconds(50));

    private readonly Dispatcher dispatcher;
    private readonly Action<string> setText;
    private readonly ClipboardRetryOptions retryOptions;
    private readonly Func<TimeSpan, CancellationToken, ValueTask> delayAsync;

    public ClipboardWriter(Dispatcher dispatcher)
        : this(
            dispatcher,
            System.Windows.Clipboard.SetText,
            DefaultRetryOptions,
            static (delay, cancellationToken) => new ValueTask(Task.Delay(delay, cancellationToken)))
    {
    }

    internal ClipboardWriter(
        Dispatcher dispatcher,
        Action<string> setText,
        ClipboardRetryOptions retryOptions,
        Func<TimeSpan, CancellationToken, ValueTask> delayAsync)
    {
        this.dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        this.setText = setText ?? throw new ArgumentNullException(nameof(setText));
        this.retryOptions = retryOptions ?? throw new ArgumentNullException(nameof(retryOptions));
        this.delayAsync = delayAsync ?? throw new ArgumentNullException(nameof(delayAsync));
    }

    public async ValueTask<ClipboardRetryResult> WriteTextAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);

        int attempts = 0;

        try
        {
            return await ClipboardRetryExecutor.ExecuteAsync(
                retryOptions,
                async token =>
                {
                    attempts++;
                    Log.Debug("Clipboard write attempt {Attempt} of {MaxAttempts}", attempts, retryOptions.MaxAttempts);
                    await SetTextOnDispatcherAsync(text, token);
                },
                delayAsync,
                IsTransientClipboardException,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new ClipboardRetryResult(false, attempts, exception);
        }
    }

    internal static bool IsTransientClipboardException(Exception exception)
    {
        return exception is ExternalException &&
            exception.HResult == ClipboardCannotOpenHResult;
    }

    private async ValueTask SetTextOnDispatcherAsync(string text, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (dispatcher.CheckAccess())
        {
            setText(text);
            return;
        }

        await dispatcher.InvokeAsync(
            () => setText(text),
            DispatcherPriority.Send,
            cancellationToken);
    }
}
