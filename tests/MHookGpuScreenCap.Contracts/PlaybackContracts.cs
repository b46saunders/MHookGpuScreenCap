using MagicOnion;
using MessagePack;

namespace MHookGpuScreenCap.Contracts;

public interface IPlaybackHostService : IService<IPlaybackHostService>
{
    UnaryResult<PlaybackResponse> LoadAsync(LoadRequest request);
    UnaryResult<PlaybackResponse> SeekAsync(SeekRequest request);
    UnaryResult<PlaybackResponse> PlayAsync(PlaybackCommand request);
    UnaryResult<PlaybackResponse> PauseAsync(PlaybackCommand request);
    UnaryResult<PlaybackResponse> GetStateAsync(PlaybackCommand request);
    UnaryResult<PlaybackResponse> ShutdownAsync(PlaybackCommand request);
}

[MessagePackObject]
public sealed record LoadRequest([property: Key(0)] string VideoPath, [property: Key(1)] long InitialPositionMilliseconds, [property: Key(2)] int Left, [property: Key(3)] int Top);

[MessagePackObject]
public sealed record SeekRequest([property: Key(0)] long PositionMilliseconds);

[MessagePackObject]
public sealed record PlaybackCommand([property: Key(0)] string RequestId);

[MessagePackObject]
public sealed record PlaybackResponse([property: Key(0)] PlaybackStatus Status, [property: Key(1)] long PositionMilliseconds, [property: Key(2)] PixelRectangle ContentRectangle, [property: Key(3)] PlaybackError? Error, [property: Key(4)] bool IsReady);

[MessagePackObject]
public sealed record PixelRectangle([property: Key(0)] int Left, [property: Key(1)] int Top, [property: Key(2)] int Width, [property: Key(3)] int Height);

[MessagePackObject]
public sealed record PlaybackError([property: Key(0)] string Code, [property: Key(1)] string Message, [property: Key(2)] bool IsTransient);

public enum PlaybackStatus
{
    NotLoaded,
    Loading,
    Paused,
    Playing,
    Faulted,
    ShuttingDown
}
