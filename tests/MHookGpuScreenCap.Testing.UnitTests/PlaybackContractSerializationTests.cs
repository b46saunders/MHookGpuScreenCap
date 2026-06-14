using MessagePack;
using MHookGpuScreenCap.Contracts;

namespace MHookGpuScreenCap.Testing.UnitTests;

public sealed class PlaybackContractSerializationTests
{
    [Fact]
    public void PlaybackResponse_RoundTripsThroughMessagePack()
    {
        var expected = new PlaybackResponse(PlaybackStatus.Paused, 1_500, new PixelRectangle(10, 20, 1280, 720), new PlaybackError("none", "diagnostic", false), true);
        var actual = MessagePackSerializer.Deserialize<PlaybackResponse>(MessagePackSerializer.Serialize(expected));
        Assert.Equal(expected, actual);
    }
}
