using System.Diagnostics;
using MHookGpuScreenCap.OCR;

namespace MHookGpuScreenCap.Testing.Tooling;

public static class OcrAttemptRunner
{
    public static async Task<OcrAttemptResult> RunAsync(IOcrEngine engine, byte[] pixels, int width, int height, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var inference = Task.Run(() => engine.RecognizeAsync(pixels, width, height), CancellationToken.None);
        try
        {
            var lines = await inference.WaitAsync(timeout, cancellationToken);
            stopwatch.Stop();
            return new OcrAttemptResult(lines, stopwatch.Elapsed);
        }
        catch (TimeoutException)
        {
            await inference;
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await inference;
            throw;
        }
    }
}

public sealed record OcrAttemptResult(IReadOnlyList<TextLine> Lines, TimeSpan Duration);
