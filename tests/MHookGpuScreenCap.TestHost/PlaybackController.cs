using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using MHookGpuScreenCap.Contracts;
using Serilog;

namespace MHookGpuScreenCap.TestHost;

public sealed class PlaybackController
{
    private readonly MainWindow _window;
    private readonly Dispatcher _dispatcher;
    private readonly Func<Task> _shutdown;
    private PlaybackStatus _status = PlaybackStatus.NotLoaded;
    private PlaybackError? _error;
    private bool _windowLoaded;
    private bool _mediaOpened;
    private bool _rendered;
    private bool _foregrounded;

    public PlaybackController(MainWindow window, Dispatcher dispatcher, Func<Task> shutdown)
    {
        _window = window;
        _dispatcher = dispatcher;
        _shutdown = shutdown;
        _window.Loaded += (_, _) => _windowLoaded = true;
    }

    public Task<PlaybackResponse> LoadAsync(LoadRequest request, CancellationToken cancellationToken) => InvokeAsync(async () =>
    {
        if (!File.Exists(request.VideoPath)) return Fault("video_not_found", $"Video file does not exist: {request.VideoPath}");
        if (request.InitialPositionMilliseconds < 0) return Fault("invalid_position", "Initial position cannot be negative.");

        Reset(PlaybackStatus.Loading);
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        RoutedEventHandler onOpened = (_, _) => opened.TrySetResult();
        EventHandler<ExceptionRoutedEventArgs> onFailed = (_, e) => failed.TrySetResult(e.ErrorException?.Message ?? "Media failed to open.");
        _window.Video.MediaOpened += onOpened;
        _window.Video.MediaFailed += onFailed;
        try
        {
            _window.Video.Source = new Uri(Path.GetFullPath(request.VideoPath));
            _window.Video.Play();
            var completed = await Task.WhenAny(opened.Task, failed.Task).WaitAsync(cancellationToken);
            if (completed == failed.Task) return Fault("media_open_failed", await failed.Task);

            _mediaOpened = true;
            var width = _window.Video.NaturalVideoWidth;
            var height = _window.Video.NaturalVideoHeight;
            if (width <= 0 || height <= 0) return Fault("invalid_media_dimensions", "Media reported invalid native dimensions.");
            PositionWindow(request.Left, request.Top, width, height);
            _window.Video.Pause();
            _window.Video.Position = TimeSpan.FromMilliseconds(request.InitialPositionMilliseconds);
            await WaitForRenderAsync(cancellationToken);
            _status = PlaybackStatus.Paused;
            BringForward();
            Log.Information("Loaded {VideoName} at {Position} ms, native size {Width}x{Height}", Path.GetFileName(request.VideoPath), request.InitialPositionMilliseconds, width, height);
            return Snapshot();
        }
        finally
        {
            _window.Video.MediaOpened -= onOpened;
            _window.Video.MediaFailed -= onFailed;
        }
    }, cancellationToken);

    public Task<PlaybackResponse> SeekAsync(SeekRequest request, CancellationToken cancellationToken) => InvokeAsync(async () =>
    {
        if (!_mediaOpened) return Fault("not_loaded", "Media is not loaded.");
        if (request.PositionMilliseconds < 0) return Fault("invalid_position", "Position cannot be negative.");
        _error = null;
        _rendered = false;
        _window.Video.Pause();
        _window.Video.Position = TimeSpan.FromMilliseconds(request.PositionMilliseconds);
        await WaitForRenderAsync(cancellationToken);
        _status = PlaybackStatus.Paused;
        BringForward();
        return Snapshot();
    }, cancellationToken);

    public Task<PlaybackResponse> PlayAsync(CancellationToken cancellationToken) => InvokeAsync(() =>
    {
        if (!_mediaOpened) return Task.FromResult(Fault("not_loaded", "Media is not loaded."));
        _error = null;
        _window.Video.Play();
        _status = PlaybackStatus.Playing;
        BringForward();
        return Task.FromResult(Snapshot());
    }, cancellationToken);

    public Task<PlaybackResponse> PauseAsync(CancellationToken cancellationToken) => InvokeAsync(() =>
    {
        if (!_mediaOpened) return Task.FromResult(Fault("not_loaded", "Media is not loaded."));
        _error = null;
        _window.Video.Pause();
        _status = PlaybackStatus.Paused;
        BringForward();
        return Task.FromResult(Snapshot());
    }, cancellationToken);

    public Task<PlaybackResponse> GetStateAsync(CancellationToken cancellationToken) => InvokeAsync(() => Task.FromResult(Snapshot()), cancellationToken);

    public Task<PlaybackResponse> ShutdownAsync(CancellationToken cancellationToken) => InvokeAsync(() =>
    {
        _status = PlaybackStatus.ShuttingDown;
        var response = Snapshot();
        _ = _shutdown();
        return Task.FromResult(response);
    }, cancellationToken);

    private async Task WaitForRenderAsync(CancellationToken cancellationToken)
    {
        var frames = 0;
        var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnRendering(object? sender, EventArgs args) { if (++frames >= 3) rendered.TrySetResult(); }
        CompositionTarget.Rendering += OnRendering;
        try
        {
            await Task.WhenAll(
                rendered.Task.WaitAsync(cancellationToken),
                Task.Delay(TimeSpan.FromMilliseconds(200), cancellationToken));
            _window.Video.Opacity = 0;
            await _dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render, cancellationToken);
            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
            _window.Video.Opacity = 1;
            await _dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render, cancellationToken);
            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
        }
        finally { CompositionTarget.Rendering -= OnRendering; }
        _rendered = true;
    }

    private void PositionWindow(int physicalLeft, int physicalTop, int width, int height)
    {
        var source = (HwndSource)PresentationSource.FromVisual(_window);
        var fromDevice = source.CompositionTarget.TransformFromDevice;
        var topLeft = fromDevice.Transform(new Point(physicalLeft, physicalTop));
        var bottomRight = fromDevice.Transform(new Point(physicalLeft + width, physicalTop + height));
        _window.Left = topLeft.X;
        _window.Top = topLeft.Y;
        _window.Width = bottomRight.X - topLeft.X;
        _window.Height = bottomRight.Y - topLeft.Y;
        _window.Video.Width = _window.Width;
        _window.Video.Height = _window.Height;
        _window.UpdateLayout();
    }

    private void BringForward()
    {
        var handle = new WindowInteropHelper(_window).Handle;
        _window.Topmost = true;
        _window.Activate();
        var foregroundThread = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        var currentThread = NativeMethods.GetCurrentThreadId();
        var attached = foregroundThread != 0 && foregroundThread != currentThread && NativeMethods.AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            var raised = NativeMethods.BringWindowToTop(handle);
            var activated = NativeMethods.SetForegroundWindow(handle);
            NativeMethods.SetFocus(handle);
            _foregrounded = raised || activated || _window.IsActive;
        }
        finally
        {
            if (attached) NativeMethods.AttachThreadInput(currentThread, foregroundThread, false);
        }
    }

    private PlaybackResponse Snapshot()
    {
        var handle = new WindowInteropHelper(_window).Handle;
        var rectangle = NativeMethods.GetWindowRect(handle, out var rect)
            ? new PixelRectangle(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : new PixelRectangle(0, 0, 0, 0);
        var ready = _windowLoaded && _mediaOpened && _rendered && _window.Topmost && _foregrounded &&
                    _status is PlaybackStatus.Paused or PlaybackStatus.Playing && rectangle.Width > 0 && rectangle.Height > 0;
        Log.Debug("State {Status}: ready={Ready}, windowLoaded={WindowLoaded}, mediaOpened={MediaOpened}, rendered={Rendered}, topmost={Topmost}, foregroundRaised={ForegroundRaised}, rect={Rectangle}",
            _status, ready, _windowLoaded, _mediaOpened, _rendered, _window.Topmost, _foregrounded, rectangle);
        return new PlaybackResponse(_status, (long)_window.Video.Position.TotalMilliseconds, rectangle, _error, ready);
    }

    private void Reset(PlaybackStatus status) { _status = status; _error = null; _mediaOpened = false; _rendered = false; _foregrounded = false; }
    private PlaybackResponse Fault(string code, string message) { _status = PlaybackStatus.Faulted; _error = new PlaybackError(code, message, false); Log.Warning("Playback fault {Code}: {Message}", code, message); return Snapshot(); }
    private Task<PlaybackResponse> InvokeAsync(Func<Task<PlaybackResponse>> action, CancellationToken cancellationToken) => _dispatcher.InvokeAsync(action, DispatcherPriority.Send, cancellationToken).Task.Unwrap();
}
