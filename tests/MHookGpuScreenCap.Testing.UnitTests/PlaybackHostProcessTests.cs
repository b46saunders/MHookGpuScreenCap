using MHookGpuScreenCap.Testing.Playback;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class PlaybackHostProcessTests
{
    [Fact]
    public async Task StartAsync_MissingExecutable_ReportsPath()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing.exe");
        var exception = await Assert.ThrowsAsync<FileNotFoundException>(() => PlaybackHostProcess.StartAsync(path, TimeSpan.FromMilliseconds(100)));
        Assert.Equal(path, exception.FileName);
    }

    [Fact]
    public async Task Client_CancelledCall_PropagatesCancellation()
    {
        await using var client = new PlaybackHostClient(new Uri("http://127.0.0.1:1"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetStateAsync(TimeSpan.FromSeconds(1), cancellation.Token));
    }

    [Fact]
    public async Task StartAsync_ProcessExitDuringStartup_IsReported()
    {
        var executable = Path.Combine(Environment.SystemDirectory, "where.exe");
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => PlaybackHostProcess.StartAsync(executable, TimeSpan.FromSeconds(2)));
        Assert.Contains("exited during startup", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Host log:", exception.Message, StringComparison.Ordinal);
    }
}
