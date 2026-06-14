using MHookGpuScreenCap.OCR;
using MHookGpuScreenCap.Testing.Tooling;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class OcrAttemptRunnerTests
{
    [Fact]
    public async Task RunAsync_UsesOneAttemptAndQuiescesTimedOutInference()
    {
        using var engine = new DelayedEngine();

        await Assert.ThrowsAsync<TimeoutException>(() => OcrAttemptRunner.RunAsync(engine, [0, 0, 0, 0], 1, 1, TimeSpan.FromMilliseconds(5)));

        Assert.Equal(1, engine.Attempts);
        Assert.True(engine.Completed);
    }

    private sealed class DelayedEngine : IOcrEngine
    {
        public int Attempts { get; private set; }
        public bool Completed { get; private set; }
        public async Task<List<TextLine>> RecognizeAsync(byte[] bgraPixels, int width, int height)
        {
            Attempts++;
            await Task.Delay(30);
            Completed = true;
            return [new TextLine { Text = "done" }];
        }
        public void Dispose() { }
    }
}
