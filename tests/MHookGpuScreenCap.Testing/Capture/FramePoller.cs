namespace MHookGpuScreenCap.Testing.Capture;

public static class FramePoller
{
    public static async Task<Frame> WaitForFreshFrameAsync(IFrameProvider provider, string regionKey, Guid previousFrameId, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            while (true)
            {
                deadline.Token.ThrowIfCancellationRequested();
                var frame = provider.GetFrame(regionKey);
                if (frame.FrameId != Guid.Empty && frame.FrameId != previousFrameId) return frame;
                await Task.Delay(20, deadline.Token);
            }
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Timed out waiting for a fresh frame for region '{regionKey}'.", exception);
        }
    }

    public static async Task<(Frame First, Frame Second)> WaitForStableFramesAsync(IFrameProvider provider, string regionKey, TimeSpan timeout, double maximumMeanAbsoluteDifference = 1.0, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            var first = await WaitForFreshFrameAsync(provider, regionKey, Guid.Empty, timeout, deadline.Token);
            while (true)
            {
                var second = await WaitForFreshFrameAsync(provider, regionKey, first.FrameId, timeout, deadline.Token);
                if (MeanAbsoluteDifference(first.Buffer, second.Buffer) <= maximumMeanAbsoluteDifference) return (first, second);
                first = second;
            }
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Timed out waiting for stable frames for region '{regionKey}'.", exception);
        }
    }

    public static double MeanAbsoluteDifference(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        if (first.Length != second.Length || first.IsEmpty) throw new ArgumentException("Frame buffers must have the same non-zero length.");
        long difference = 0;
        for (var index = 0; index < first.Length; index++) difference += Math.Abs(first[index] - second[index]);
        return (double)difference / first.Length;
    }
}
