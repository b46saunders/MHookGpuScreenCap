using Grpc.Core;
using Grpc.Net.Client;
using MagicOnion.Client;
using MHookGpuScreenCap.Contracts;

namespace MHookGpuScreenCap.Testing.Playback;

public sealed class PlaybackHostClient : IAsyncDisposable
{
    private readonly GrpcChannel _channel;
    private readonly IPlaybackHostService _client;
    private readonly Action? _beforeCall;

    public PlaybackHostClient(Uri endpoint, Action? beforeCall = null)
    {
        _channel = GrpcChannel.ForAddress(endpoint);
        _client = MagicOnionClient.Create<IPlaybackHostService>(_channel);
        _beforeCall = beforeCall;
    }

    public Task<PlaybackResponse> LoadAsync(LoadRequest request, TimeSpan timeout, CancellationToken cancellationToken = default) =>
        InvokeAsync(client => client.LoadAsync(request), timeout, cancellationToken);
    public Task<PlaybackResponse> SeekAsync(long positionMilliseconds, TimeSpan timeout, CancellationToken cancellationToken = default) =>
        InvokeAsync(client => client.SeekAsync(new SeekRequest(positionMilliseconds)), timeout, cancellationToken);
    public Task<PlaybackResponse> PlayAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        InvokeAsync(client => client.PlayAsync(Command()), timeout, cancellationToken);
    public Task<PlaybackResponse> PauseAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        InvokeAsync(client => client.PauseAsync(Command()), timeout, cancellationToken);
    public Task<PlaybackResponse> GetStateAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        InvokeAsync(client => client.GetStateAsync(Command()), timeout, cancellationToken);
    public Task<PlaybackResponse> ShutdownAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        InvokeAsync(client => client.ShutdownAsync(Command()), timeout, cancellationToken);

    private async Task<PlaybackResponse> InvokeAsync(Func<IPlaybackHostService, MagicOnion.UnaryResult<PlaybackResponse>> call, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        _beforeCall?.Invoke();
        var scoped = _client.WithOptions(new CallOptions(deadline: deadline, cancellationToken: cancellationToken));
        try { return await call(scoped); }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.Cancelled && cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("Playback host RPC was cancelled.", exception, cancellationToken);
        }
    }

    private static PlaybackCommand Command() => new(Guid.NewGuid().ToString("N"));
    public ValueTask DisposeAsync()
    {
        _channel.Dispose();
        return ValueTask.CompletedTask;
    }
}
