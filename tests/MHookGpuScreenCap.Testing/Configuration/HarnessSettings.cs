namespace MHookGpuScreenCap.Testing.Configuration;

public sealed class HarnessSettings
{
    public OcrSettings Ocr { get; init; } = new();
    public PlaybackSettings Playback { get; init; } = new();
    public AssetSettings Assets { get; init; } = new();
    public ThresholdSettings Thresholds { get; init; } = new();
    public TimeoutSettings Timeouts { get; init; } = new();
}

public sealed class OcrSettings
{
    public string ModelPath { get; init; } = string.Empty;
    public string DictPath { get; init; } = string.Empty;
    public int MaxThreads { get; init; } = 24;
}

public sealed class PlaybackSettings { public int Left { get; init; } public int Top { get; init; } }

public sealed class AssetSettings
{
    public string VideoPath { get; init; } = "example-capture.mp4";
    public string ManifestPath { get; init; } = "Fixtures/example-capture.expected.json";
}

public sealed class ThresholdSettings
{
    public double TextSimilarity { get; init; } = 0.90;
    public int PerceptualHashDistance { get; init; } = 6;
    public double Ssim { get; init; } = 0.95;
    public int PipelineLatencyMilliseconds { get; init; } = 2_000;
    public int ContinuousPollMilliseconds { get; init; } = 100;
    public int TransitionToleranceMilliseconds { get; init; } = 500;
}

public sealed class TimeoutSettings
{
    public int HostStartupMilliseconds { get; init; } = 15_000;
    public int MediaReadyMilliseconds { get; init; } = 15_000;
    public int SeekRenderMilliseconds { get; init; } = 10_000;
    public int FrameAcquisitionMilliseconds { get; init; } = 5_000;
    public int OcrMilliseconds { get; init; } = 10_000;
    public int CleanupMilliseconds { get; init; } = 3_000;
}
