using System.Windows;
using System.Windows.Threading;
using System.Runtime.InteropServices;

namespace ScreenCapHelper.DesktopTests.Infrastructure;

internal sealed class ClipboardScope : IDisposable
{
    private readonly string? originalText;
    private bool disposed;

    internal ClipboardScope(string sentinel)
    {
        originalText = Invoke(() => Clipboard.ContainsText() ? Clipboard.GetText() : null);
        SetText(sentinel);
    }

    internal static void SetText(string text) => Invoke(() => Clipboard.SetText(text));

    internal static string GetText() => Invoke(() => Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty);

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (originalText is not null)
        {
            SetText(originalText);
        }
    }

    private static T Invoke<T>(Func<T> action)
    {
        Exception? lastFailure = null;
        for (int attempt = 1; attempt <= 20; attempt++)
        {
            try
            {
                return InvokeOnce(action);
            }
            catch (COMException exception) when (exception.HResult == unchecked((int)0x800401D0))
            {
                lastFailure = exception;
                Thread.Sleep(25);
            }
        }

        throw lastFailure ?? new InvalidOperationException("Clipboard operation failed without an exception.");
    }

    private static T InvokeOnce<T>(Func<T> action)
    {
        T? result = default;
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            throw failure;
        }

        return result!;
    }

    private static void Invoke(Action action) => Invoke(() =>
    {
        action();
        return true;
    });
}
