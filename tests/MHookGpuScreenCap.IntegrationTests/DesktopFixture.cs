using MHookGpuScreenCap.Contracts;
using MHookGpuScreenCap.Testing.Capture;
using MHookGpuScreenCap.Testing.Playback;

namespace MHookGpuScreenCap.IntegrationTests;

public sealed class DesktopFixture : IAsyncLifetime
{
    public PlaybackHostProcess? Host { get; private set; }
    public PlaybackResponse? LoadedState { get; private set; }
    public DesktopOutputSnapshot? Desktop { get; private set; }
    public Exception? InitializationError { get; private set; }

    public async Task InitializeAsync()
    {
        try
        {
            Desktop = DesktopEnvironmentInspector.InspectFirstOutput();
            ValidateHostDesktop(Desktop);
            var hostPath = Path.Combine(AppContext.BaseDirectory, "TestHost", "MHookGpuScreenCap.TestHost.exe");
            Host = await PlaybackHostProcess.StartAsync(hostPath, TimeSpan.FromSeconds(15));
            var videoPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "example-capture.mp4");
            LoadedState = await Host.Client.LoadAsync(new LoadRequest(videoPath, 0, 0, 0), TimeSpan.FromSeconds(15));
            EnsureSuccessful(LoadedState);
            if (!PixelCoordinates.Contains(Desktop.Bounds, LoadedState.ContentRectangle))
                throw new InvalidOperationException($"Playback rectangle {LoadedState.ContentRectangle} is outside first DXGI output {Desktop.Bounds}.");
        }
        catch (Exception exception)
        {
            InitializationError = exception;
        }
    }

    public async Task DisposeAsync()
    {
        if (Host is not null) await Host.DisposeAsync();
    }

    public void EnsureReady()
    {
        if (InitializationError is not null)
            throw new Xunit.Sdk.XunitException($"Desktop fixture initialization failed: {InitializationError}{Environment.NewLine}{Host?.GetDiagnostics()}");
        Assert.NotNull(Host);
        Assert.NotNull(LoadedState);
    }

    public static void EnsureSuccessful(PlaybackResponse response)
    {
        if (response.Error is not null) throw new Xunit.Sdk.XunitException($"Host error {response.Error.Code}: {response.Error.Message}");
    }

    private static void ValidateHostDesktop(DesktopOutputSnapshot desktop)
    {
        var errors = new List<string>();
        if (!desktop.IsWindows) errors.Add("Windows is required.");
        if (!desktop.IsInteractive) errors.Add("An interactive, unlocked desktop is required.");
        if (!desktop.HasHardwareOutput) errors.Add("The first hardware adapter has no DXGI output.");
        if (errors.Count > 0) throw new InvalidOperationException(string.Join(" ", errors));
    }
}
