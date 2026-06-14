using MHookGpuScreenCap.Contracts;

namespace MHookGpuScreenCap.IntegrationTests;

[Collection(DesktopTestCollection.Name)]
public sealed class PlaybackHostContractTests(DesktopFixture fixture)
{
    [Fact]
    public void DesktopPrerequisites_AreAvailable() => fixture.EnsureReady();

    [Fact]
    public async Task Host_LoadSeekPlayPauseAndState_AreDeterministic()
    {
        fixture.EnsureReady();
        var host = fixture.Host!;
        var loaded = fixture.LoadedState!;
        Assert.True(loaded.IsReady);
        Assert.Equal(PlaybackStatus.Paused, loaded.Status);
        Assert.Equal(new PixelRectangle(0, 0, 1574, 866), loaded.ContentRectangle);
        Assert.Equal("127.0.0.1", host.Endpoint.Host);
        Assert.True(File.Exists(host.LogPath), $"Expected stable host log at '{host.LogPath}'.");

        var seek = await host.Client.SeekAsync(250, TimeSpan.FromSeconds(10));
        DesktopFixture.EnsureSuccessful(seek);
        Assert.True(seek.IsReady);
        Assert.Equal(PlaybackStatus.Paused, seek.Status);
        Assert.InRange(seek.PositionMilliseconds, 100, 400);
        Assert.Equal(loaded.ContentRectangle, seek.ContentRectangle);

        var play = await host.Client.PlayAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(PlaybackStatus.Playing, play.Status);
        await Task.Delay(100);
        var pause = await host.Client.PauseAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(PlaybackStatus.Paused, pause.Status);
        var state = await host.Client.GetStateAsync(TimeSpan.FromSeconds(2));
        Assert.True(state.IsReady);
        Assert.Equal(PlaybackStatus.Paused, state.Status);

        var invalid = await host.Client.SeekAsync(-1, TimeSpan.FromSeconds(2));
        Assert.Equal(PlaybackStatus.Faulted, invalid.Status);
        Assert.Equal("invalid_position", invalid.Error?.Code);
        DesktopFixture.EnsureSuccessful(await host.Client.SeekAsync(250, TimeSpan.FromSeconds(10)));
    }
}
