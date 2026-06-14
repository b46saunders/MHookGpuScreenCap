using System.Diagnostics;
using System.Drawing;
using Serilog;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Direct3D;

namespace MHookGpuScreenCap.DXGI;

public class DxgiScreenCapture : IFrameProvider
{
    private class RegionState
    {
        public Rectangle Rect;
        public byte[] BufferA;
        public byte[] BufferB;
        public byte[] CurrentFrame;
        public Guid FrameId;

        public RegionState(Rectangle rect, int bytesPerPixel)
        {
            Rect = rect;
            int size = rect.Width * rect.Height * bytesPerPixel;
            BufferA = new byte[size];
            BufferB = new byte[size];
            CurrentFrame = BufferA;
            FrameId = Guid.Empty;
        }
    }

    private readonly IDXGIOutput1 _output1;
    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _deviceContext;
    private ID3D11Texture2D _stagingTexture;

    private readonly Dictionary<string, RegionState> _regions;

    private Thread? _captureThread;
    private volatile bool _running;

    private long _lastReportTimestamp = Stopwatch.GetTimestamp();
    private long _iterations = 0;
    private long _accumulatedTicks = 0;
    private static readonly double TickToMs = 1000.0 / Stopwatch.Frequency;

    private const int BytesPerPixel = 4;

    public DxgiScreenCapture(Dictionary<string, Rectangle> regions)
    {
        if (regions == null || regions.Count == 0)
            throw new ArgumentException("regions must be non-null and contain at least one entry.");

        var sw = new Stopwatch();
        sw.Restart();

        global::Vortice.DXGI.DXGI.CreateDXGIFactory1<IDXGIFactory1>(out var factory);
        Log.Debug("DXGI factory created in {ElapsedMs} ms", sw.ElapsedMilliseconds);

        if (factory == null)
        {
            Log.Error("Failed to create DXGI factory");
            ThrowOperationNotSupported();
        }

        IDXGIOutput1? output1 = null;
        ID3D11Device? device = null;
        ID3D11DeviceContext? deviceContext = null;
        ID3D11Texture2D? stagingTexture = null;

        #pragma warning disable CS8602
        try
        {
            using (factory)
            {
                sw.Restart();
                IDXGIAdapter1? outputAdapter = null;
                uint adapterIndex = 0;
                int skippedSoftwareAdapters = 0;
while (factory.EnumAdapters1(adapterIndex, out IDXGIAdapter1? adapter).Success)
                    {
                        adapterIndex++;
                        AdapterDescription1 desc = adapter!.Description1;

                    if ((desc.Flags & AdapterFlags.Software) != AdapterFlags.None)
                    {
                        Log.Debug("Skipping software adapter: {Name}", desc.Description);
                        adapter.Dispose();
                        skippedSoftwareAdapters++;
                        continue;
                    }

                    Log.Information("Selected GPU adapter: {Name}", desc.Description);
                    outputAdapter = adapter;
                    break;
                }
                Log.Debug("Scanned {Total} adapters, selected first hardware adapter, skipped {Skipped} software adapters in {ElapsedMs} ms", adapterIndex, skippedSoftwareAdapters, sw.ElapsedMilliseconds);

                if (outputAdapter == null)
                {
                    Log.Error("No hardware GPU adapter found");
                    ThrowOperationNotSupported();
                }

                sw.Restart();
                var output = outputAdapter.EnumOutputs(0, out var tempOutput).Success ? tempOutput! : null;
                if (output == null)
                {
                    Log.Error("Failed to enumerate output on adapter");
                    ThrowOperationNotSupported();
                }

                output1 = output.QueryInterface<IDXGIOutput1>()!;
                Log.Debug("DXGI output queried in {ElapsedMs} ms", sw.ElapsedMilliseconds);

                sw.Restart();

#if DEBUG
                var flagsToUse = DeviceCreationFlags.Debug;
#else
                var flagsToUse = DeviceCreationFlags.None;
#endif
                var featureLevels = new[] { FeatureLevel.Level_11_0 };

                var res = D3D11.D3D11CreateDevice(
                    outputAdapter, DriverType.Unknown,
                    flagsToUse,
                    featureLevels, out device, out deviceContext);

                if (!res.Success)
                {
                    int hresult = res.Code;
                    Log.Error(
                        "D3D11 device creation failed | HRESULT: 0x{HResult:X8} | Flags: {Flags}",
                        hresult, flagsToUse);
                    ThrowOperationNotSupported();
                }

                Log.Debug(
                    "D3D11 device created in {ElapsedMs} ms | FeatureLevel: {FeatureLevel}",
                    sw.ElapsedMilliseconds,
                    device.FeatureLevel
                );

                var desktopRect = new Rectangle(
                    0,
                    0,
                    output1.Description.DesktopCoordinates.Right,
                    output1.Description.DesktopCoordinates.Bottom
                );

                Log.Information("Desktop resolution: {Width}x{Height}", desktopRect.Width, desktopRect.Height);

                var texture2dDescription = new Texture2DDescription
                {
                    ArraySize = 1,
                    CPUAccessFlags = CpuAccessFlags.Read,
                    Format = Format.B8G8R8A8_UNorm,
                    MipLevels = 1,
                    SampleDescription = { Count = 1, Quality = 0 },
                    Usage = ResourceUsage.Staging,
                    Height = (uint)desktopRect.Height,
                    Width = (uint)desktopRect.Width
                };

                stagingTexture = device.CreateTexture2D(texture2dDescription);
            }
        }
        #pragma warning restore CS8602
        catch
        {
            output1?.Dispose();
            device?.Dispose();
            deviceContext?.Dispose();
            stagingTexture?.Dispose();
            throw;
        }

        _output1 = output1;
        _device = device;
        _deviceContext = deviceContext;
        _stagingTexture = stagingTexture;

        _regions = new Dictionary<string, RegionState>(regions.Count);
        foreach (var kvp in regions)
        {
            var key = kvp.Key;
            var rect = kvp.Value;
            if (rect.Width <= 0 || rect.Height <= 0)
                throw new ArgumentException($"Region '{key}' has non-positive dimensions.");

            _regions[key] = new RegionState(rect, BytesPerPixel);
            Log.Debug("Registered region {Key}: {Width}x{Height} at ({X}, {Y})", key, rect.Width, rect.Height, rect.X, rect.Y);
        }
        Log.Information("Constructed DxgiScreenCapture with {Count} regions", _regions.Count);

        void ThrowOperationNotSupported() => throw new NotSupportedException("Failed to initialize DXGI screen capture.");
    }

    public void Start()
    {
        if (_running)
        {
            Log.Debug("DxgiScreenCapture already running, ignoring Start() call");
            return;
        }
        _running = true;
        _captureThread = new Thread(CaptureLoop) { IsBackground = true, Name = "DxgiScreenCapture.CaptureLoop" };
        _captureThread.Start();
        Log.Information("DxgiScreenCapture capture thread started");
    }

    public void Stop()
    {
        Log.Information("Stopping DxgiScreenCapture capture thread");
        _running = false;
        try
        {
            _captureThread?.Join();
        }
        catch (ThreadStateException) { }
        _captureThread = null!;
        Log.Information("DxgiScreenCapture capture thread stopped");
    }

    public Frame GetFrame(string regionKey)
    {
        if (!_regions.TryGetValue(regionKey, out var state))
            throw new KeyNotFoundException($"Region key '{regionKey}' not found.");

        var buf = Volatile.Read(ref state.CurrentFrame);
        var rect = state.Rect;
        return new Frame(buf, state.FrameId, rect.Width, rect.Height);
    }

    public void CaptureLoop()
    {
        var t = Task.Run(async () =>
        {
            Log.Debug("Attempting to duplicate output for screen capture");
            using var duplicatedOutput = _output1.DuplicateOutput(_device);
            Log.Debug("Output duplicated successfully");

            int frameCount = 0;
            while (_running)
            {
                long start = Stopwatch.GetTimestamp();

                var acquireResult =
                    duplicatedOutput.AcquireNextFrame(500, out var frameInfo, out var desktopResource);

                if (!acquireResult.Success)
                {
                    Log.Debug("AcquireNextFrame failed: {Result}", acquireResult);
                }

                unsafe
                {
                    if (desktopResource != null)
                    {
                        using (desktopResource)
                        {
                            using var tempTexture = desktopResource.QueryInterface<ID3D11Texture2D>();

                            _deviceContext.CopyResource(_stagingTexture, tempTexture);

                            var dataBox = _deviceContext.Map(_stagingTexture, 0, MapMode.Read);

                            byte* srcPtr = (byte*)dataBox.DataPointer;

                            foreach (var kvp in _regions)
                            {
                                var state = kvp.Value;
                                var rect = state.Rect;

                                byte[] backBuffer = state.BufferB;
                                fixed (byte* dstPtr = backBuffer)
                                {
                                    for (int y = 0; y < rect.Height; y++)
                                    {
                                        byte* srcRow = srcPtr + (rect.Y + y) * dataBox.RowPitch +
                                                       rect.X * BytesPerPixel;
                                        byte* dstRow = dstPtr + y * rect.Width * BytesPerPixel;

                                        Buffer.MemoryCopy(srcRow, dstRow, rect.Width * BytesPerPixel,
                                            rect.Width * BytesPerPixel);
                                    }
                                }

                                var oldFront = Volatile.Read(ref state.CurrentFrame);
                                Volatile.Write(ref state.CurrentFrame, backBuffer);

                                state.BufferB = oldFront;
                                state.FrameId = Guid.NewGuid();
                            }

                            _deviceContext.Unmap(_stagingTexture, 0);
                        }
                    }
                }

                duplicatedOutput.ReleaseFrame();

                long end = Stopwatch.GetTimestamp();
                _iterations++;
                _accumulatedTicks += (end - start);
                frameCount++;

                await Task.Delay(30);

                long now = end;
                long elapsedTicks = now - _lastReportTimestamp;

                if (elapsedTicks >= Stopwatch.Frequency * 5)
                {
                    double elapsedMs = elapsedTicks * TickToMs;
                    double avgLoopMs = (_accumulatedTicks * TickToMs) / _iterations;
                    double loopsPerSecond = (_iterations / (elapsedMs / 1000.0));

                    Log.Information("CaptureLoop stats: {LoopsPerSecond:F1} Hz, avg {AvgLoopMs:F3} ms/loop, {TotalFrames} frames over {ElapsedSec:F1}s",
                        loopsPerSecond, avgLoopMs, frameCount, elapsedMs / 1000.0);

                    _iterations = 0;
                    _accumulatedTicks = 0;
                    _lastReportTimestamp = now;
                    frameCount = 0;
                }
            }

            Log.Debug("CaptureLoop exiting");
        });

        t.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        Log.Debug("Disposing DxgiScreenCapture resources");
        Stop();

        try { _stagingTexture?.Dispose(); } catch { }
        _stagingTexture = null!;

        try { _deviceContext?.Flush(); } catch { }
        try { _deviceContext?.Dispose(); } catch { }
        try { _device?.Dispose(); } catch { }
        try { _output1?.Dispose(); } catch { }

        Log.Debug("DxgiScreenCapture disposed");
    }
}
