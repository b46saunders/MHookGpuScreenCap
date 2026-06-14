using System.Drawing;
using MHookGpuScreenCap.DXGI;
using MHookGpuScreenCap.Testing.Capture;

namespace MHookGpuScreenCap.IntegrationTests;

[Collection(DesktopTestCollection.Name)]
public sealed class DxgiCaptureTests(DesktopFixture fixture)
{
    [Fact]
    public async Task ReportedVideoRegion_ReachesDxgiCapturePath()
    {
        fixture.EnsureReady();
        var content = fixture.LoadedState!.ContentRectangle;
        var width = content.Width;
        var height = content.Height;
        var rectangle = new Rectangle(content.Left, content.Top, width, height);
        var captureRectangle = new MHookGpuScreenCap.Contracts.PixelRectangle(rectangle.Left, rectangle.Top, rectangle.Width, rectangle.Height);
        var overlaps = DesktopOcclusionInspector.FindOverlaps(captureRectangle, fixture.Host!.ProcessId);
        Assert.True(overlaps.Count == 0, $"Capture region is overlapped by: {string.Join(", ", overlaps.Select(x => $"PID {x.ProcessId} '{x.Title}' {x.Rectangle}"))}");
        using var capture = new DxgiScreenCapture(new Dictionary<string, Rectangle> { ["video"] = rectangle });
        capture.Start();
        DesktopFixture.EnsureSuccessful(await fixture.Host.Client.SeekAsync(1_000, TimeSpan.FromSeconds(10)));
        var initial = await FramePoller.WaitForFreshFrameAsync(capture, "video", Guid.Empty, TimeSpan.FromSeconds(5));
        DesktopFixture.EnsureSuccessful(await fixture.Host.Client.PlayAsync(TimeSpan.FromSeconds(2)));
        await Task.Delay(500);
        DesktopFixture.EnsureSuccessful(await fixture.Host.Client.PauseAsync(TimeSpan.FromSeconds(2)));
        var frame = await FramePoller.WaitForFreshFrameAsync(capture, "video", initial.FrameId, TimeSpan.FromSeconds(5));
        Assert.Equal(width, frame.Width);
        Assert.Equal(height, frame.Height);
        Assert.Equal(width * height * 4, frame.Buffer.Length);
        Assert.NotEqual(Guid.Empty, frame.FrameId);
        Assert.True(frame.Buffer.Distinct().Take(2).Count() > 1, "Captured video crop was a single flat byte value.");
    }

}
