using MagicOnion;
using MagicOnion.Server;
using MHookGpuScreenCap.Contracts;
using Serilog;

namespace MHookGpuScreenCap.TestHost;

public sealed class PlaybackHostService(PlaybackController controller) : ServiceBase<IPlaybackHostService>, IPlaybackHostService
{
    public UnaryResult<PlaybackResponse> LoadAsync(LoadRequest request) => CallAsync(nameof(LoadAsync), ct => controller.LoadAsync(request, ct));
    public UnaryResult<PlaybackResponse> SeekAsync(SeekRequest request) => CallAsync(nameof(SeekAsync), ct => controller.SeekAsync(request, ct));
    public UnaryResult<PlaybackResponse> PlayAsync(PlaybackCommand request) => CallAsync(nameof(PlayAsync), controller.PlayAsync);
    public UnaryResult<PlaybackResponse> PauseAsync(PlaybackCommand request) => CallAsync(nameof(PauseAsync), controller.PauseAsync);
    public UnaryResult<PlaybackResponse> GetStateAsync(PlaybackCommand request) => CallAsync(nameof(GetStateAsync), controller.GetStateAsync);
    public UnaryResult<PlaybackResponse> ShutdownAsync(PlaybackCommand request) => CallAsync(nameof(ShutdownAsync), controller.ShutdownAsync);

    private async UnaryResult<PlaybackResponse> CallAsync(string operation, Func<CancellationToken, Task<PlaybackResponse>> action)
    {
        Log.Debug("RPC {Operation}", operation);
        try { return await action(Context.CallContext.CancellationToken); }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception)
        {
            Log.Error(exception, "RPC {Operation} failed", operation);
            return new PlaybackResponse(PlaybackStatus.Faulted, 0, new PixelRectangle(0, 0, 0, 0), new PlaybackError("host_exception", exception.Message, false), false);
        }
    }
}
