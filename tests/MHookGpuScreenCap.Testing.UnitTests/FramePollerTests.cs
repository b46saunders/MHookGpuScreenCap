using MHookGpuScreenCap.Testing.Capture;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class FramePollerTests
{
    [Fact]
    public async Task WaitForFreshFrameAsync_IgnoresEmptyAndPreviousIds()
    {
        var previous = Guid.NewGuid();
        using var provider = new SequenceFrameProvider(
            new Frame([0], Guid.Empty, 1, 1),
            new Frame([0], previous, 1, 1),
            new Frame([1], Guid.NewGuid(), 1, 1));
        var result = await FramePoller.WaitForFreshFrameAsync(provider, "region", previous, TimeSpan.FromSeconds(1));
        Assert.Equal(1, result.Buffer[0]);
    }

    [Fact]
    public void MeanAbsoluteDifference_ComputesPerByteDifference() =>
        Assert.Equal(2.0, FramePoller.MeanAbsoluteDifference([0, 4], [2, 6]));

    [Fact]
    public async Task WaitForStableFramesAsync_ReturnsConsecutiveMatchingFrames()
    {
        using var provider = new SequenceFrameProvider(
            new Frame([0, 0], Guid.NewGuid(), 1, 1),
            new Frame([10, 10], Guid.NewGuid(), 1, 1),
            new Frame([10, 10], Guid.NewGuid(), 1, 1));

        var result = await FramePoller.WaitForStableFramesAsync(provider, "region", TimeSpan.FromSeconds(1), maximumMeanAbsoluteDifference: 0);

        Assert.Equal(result.First.Buffer, result.Second.Buffer);
        Assert.NotEqual(result.First.FrameId, result.Second.FrameId);
    }

    [Fact]
    public async Task WaitForFreshFrameAsync_ReportsTimeoutSeparatelyFromCancellation()
    {
        using var provider = new SequenceFrameProvider(new Frame([0], Guid.Empty, 1, 1));
        await Assert.ThrowsAsync<TimeoutException>(() => FramePoller.WaitForFreshFrameAsync(provider, "region", Guid.Empty, TimeSpan.FromMilliseconds(30)));
    }

    private sealed class SequenceFrameProvider(params Frame[] frames) : IFrameProvider
    {
        private int _index;
        public void Start() { }
        public void Stop() { }
        public Frame GetFrame(string regionKey) => frames[Math.Min(_index++, frames.Length - 1)];
        public void Dispose() { }
    }
}
