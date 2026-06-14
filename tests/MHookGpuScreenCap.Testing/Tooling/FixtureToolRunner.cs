using System.Diagnostics;
using System.Drawing;
using MHookGpuScreenCap.Contracts;
using MHookGpuScreenCap.DXGI;
using MHookGpuScreenCap.OCR;
using MHookGpuScreenCap.Testing.Capture;
using MHookGpuScreenCap.Testing.Configuration;
using MHookGpuScreenCap.Testing.Fixtures;
using MHookGpuScreenCap.Testing.Playback;
using MHookGpuScreenCap.Testing.Validation;
using Serilog;

namespace MHookGpuScreenCap.Testing.Tooling;

public sealed class FixtureToolRunner
{
    public async Task<ToolRunResult> RunAsync(ToolCommand command, CancellationToken cancellationToken = default)
    {
        var settingsPath = ResolveSettingsPath(command.SettingsPath);
        var settingsDirectory = Path.GetDirectoryName(settingsPath)!;
        var settings = SettingsLoader.Load(settingsPath);
        var specPath = Path.GetFullPath(command.SpecPath!);
        if (!File.Exists(specPath)) throw new FileNotFoundException("Generation spec was not found.", specPath);
        var spec = GenerationSpec.Load(specPath);

        var validationErrors = HarnessStaticValidator.Validate(settings, null, settingsDirectory, requireManifestFile: false).Errors
            .Concat(GenerationSpecValidator.Validate(spec, command.CheckpointIds).Errors).ToArray();
        if (validationErrors.Length > 0) throw new HarnessValidationException(validationErrors);

        var videoPath = Resolve(settings.Assets.VideoPath, settingsDirectory);
        var modelPath = OcrPipelineFactory.Resolve(settings.Ocr.ModelPath, settingsDirectory);
        var dictionaryPath = OcrPipelineFactory.Resolve(settings.Ocr.DictPath, settingsDirectory);
        var outputDirectory = ResolveOutputDirectory(command);
        EnsureOutputIsNotApprovedFixtureDirectory(outputDirectory, settings, settingsDirectory);

        var selected = SelectCheckpoints(spec, command);
        FixtureManifest? existingDraft = null;
        var draftManifestPath = Path.Combine(outputDirectory, DraftOutput.ManifestFileName);
        if (command.Kind == ToolCommandKind.Generate && command.CheckpointIds.Count > 0 && File.Exists(draftManifestPath))
            existingDraft = FixtureManifest.Load(draftManifestPath);

        if (command.Kind != ToolCommandKind.Generate || command.CheckpointIds.Count == 0)
            DraftOutput.EnsureFullGenerationDestination(outputDirectory);
        else
        {
            Directory.CreateDirectory(outputDirectory);
            Directory.CreateDirectory(Path.Combine(outputDirectory, DraftOutput.ReferencesDirectoryName));
        }

        Log.CloseAndFlush();
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Console()
            .WriteTo.File(Path.Combine(outputDirectory, "tool.log"), flushToDiskInterval: TimeSpan.FromSeconds(1))
            .CreateLogger();

        var desktop = DesktopEnvironmentInspector.InspectFirstOutput();
        var desktopValidation = HarnessStaticValidator.ValidateDesktop(
            new DesktopPrerequisiteSnapshot(desktop.IsWindows, desktop.IsInteractive, desktop.HasHardwareOutput, desktop.IsSdr,
                new PixelRegion { Left = desktop.Bounds.Left, Top = desktop.Bounds.Top, Width = desktop.Bounds.Width, Height = desktop.Bounds.Height }),
            new PixelRegion { Left = settings.Playback.Left, Top = settings.Playback.Top, Width = spec.VideoWidth, Height = spec.VideoHeight });
        desktopValidation.ThrowIfInvalid();

        var hostPath = Path.Combine(AppContext.BaseDirectory, "TestHost", "MHookGpuScreenCap.TestHost.exe");
        PlaybackHostProcess? host = null;
        try
        {
            using var ocr = OcrPipelineFactory.Create(settings.Ocr, settingsDirectory);
            var modelHash = ArtifactIO.Sha256(modelPath);
            var dictionaryHash = ArtifactIO.Sha256(dictionaryPath);
            host = await PlaybackHostProcess.StartAsync(hostPath, Milliseconds(settings.Timeouts.HostStartupMilliseconds), cancellationToken);
            var loaded = await host.Client.LoadAsync(new LoadRequest(videoPath, 0, settings.Playback.Left, settings.Playback.Top),
                Milliseconds(settings.Timeouts.MediaReadyMilliseconds), cancellationToken);
            EnsureSuccessful(loaded);
            if (loaded.ContentRectangle.Width != spec.VideoWidth || loaded.ContentRectangle.Height != spec.VideoHeight)
                throw new InvalidDataException($"Generation spec dimensions {spec.VideoWidth}x{spec.VideoHeight} do not match loaded video {loaded.ContentRectangle.Width}x{loaded.ContentRectangle.Height}.");
            if (!PixelCoordinates.Contains(desktop.Bounds, loaded.ContentRectangle))
                throw new InvalidOperationException($"Playback rectangle {loaded.ContentRectangle} is outside first DXGI output {desktop.Bounds}.");

            var overlaps = DesktopOcclusionInspector.FindOverlaps(loaded.ContentRectangle, host.ProcessId);
            if (overlaps.Count > 0)
                throw new InvalidOperationException($"Playback region is overlapped by: {string.Join(", ", overlaps.Select(x => $"PID {x.ProcessId} '{x.Title}' {x.Rectangle}"))}");

            var regions = BuildCaptureRegions(selected, loaded.ContentRectangle);
            using var capture = new DxgiScreenCapture(regions);
            capture.Start();
            var generated = await CaptureAsync(command.Kind, selected, spec, settings, desktop, host, capture, ocr,
                outputDirectory, videoPath, modelPath, modelHash, dictionaryPath, dictionaryHash, cancellationToken);

            if (command.Kind == ToolCommandKind.Generate)
            {
                var merged = DraftOutput.Merge(existingDraft, generated, command.CheckpointIds);
                merged.Save(draftManifestPath);
                Log.Information("Draft manifest written to {DraftManifest}", draftManifestPath);
                return new ToolRunResult(settingsPath, specPath, videoPath, outputDirectory, draftManifestPath, selected.Count);
            }

            return new ToolRunResult(settingsPath, specPath, videoPath, outputDirectory, null, selected.Count);
        }
        catch
        {
            if (host is not null)
            {
                Log.Error("Playback host failure diagnostics:{NewLine}{Diagnostics}", Environment.NewLine, host.GetDiagnostics());
                try { host.CopyActiveLog(outputDirectory); } catch (Exception exception) { Log.Warning(exception, "Could not copy the active host log."); }
            }
            throw;
        }
        finally
        {
            if (host is not null) await host.DisposeAsync();
        }
    }

    private static async Task<FixtureManifest> CaptureAsync(
        ToolCommandKind kind,
        IReadOnlyList<GenerationCheckpoint> checkpoints,
        GenerationSpec spec,
        HarnessSettings settings,
        DesktopOutputSnapshot desktop,
        PlaybackHostProcess host,
        DxgiScreenCapture capture,
        IOcrEngine ocr,
        string outputDirectory,
        string videoPath,
        string modelPath,
        string modelHash,
        string dictionaryPath,
        string dictionaryHash,
        CancellationToken cancellationToken)
    {
        var generated = new List<CheckpointDefinition>();
        foreach (var checkpoint in checkpoints)
        {
            var seek = await host.Client.SeekAsync(checkpoint.TimestampMilliseconds, Milliseconds(settings.Timeouts.SeekRenderMilliseconds), cancellationToken);
            EnsureSuccessful(seek);
            var generatedRegions = new List<RegionDefinition>();
            foreach (var region in checkpoint.Regions)
            {
                var key = CaptureKey(checkpoint.Id, region.Id);
                var captureStopwatch = Stopwatch.StartNew();
                var (_, stable) = await FramePoller.WaitForStableFramesAsync(capture, key, Milliseconds(settings.Timeouts.FrameAcquisitionMilliseconds), cancellationToken: cancellationToken);
                captureStopwatch.Stop();
                var pixels = stable.Buffer.ToArray();
                var attempt = await OcrAttemptRunner.RunAsync(ocr, pixels, stable.Width, stable.Height, Milliseconds(settings.Timeouts.OcrMilliseconds), cancellationToken);
                var lines = attempt.Lines;
                var referenceName = DraftOutput.ReferenceFileName(checkpoint.Id, region.Id);
                var referenceRelativePath = Path.Combine(DraftOutput.ReferencesDirectoryName, referenceName).Replace('\\', '/');
                var referencePath = Path.Combine(outputDirectory, DraftOutput.ReferencesDirectoryName, referenceName);
                ArtifactIO.WriteBgraPng(referencePath, pixels, stable.Width, stable.Height);
                var rawText = lines.Select(x => x.Text).ToArray();
                var normalizedText = rawText.Where(x => !string.IsNullOrWhiteSpace(x)).Select(TextNormalizer.Normalize).ToArray();
                var confidence = lines.SelectMany(x => x.CharScores).Select(x => (double)x).ToArray();
                var diagnostic = new CheckpointRegionDiagnostic(
                    checkpoint.Id, checkpoint.TimestampMilliseconds, seek.PositionMilliseconds, region.Id, stable.FrameId,
                    stable.Width, stable.Height, captureStopwatch.ElapsedMilliseconds, (long)attempt.Duration.TotalMilliseconds, rawText, normalizedText, confidence,
                    confidence.Length == 0 ? null : confidence.Average(), Path.GetFileName(modelPath), modelHash,
                    Path.GetFileName(dictionaryPath), dictionaryHash, Path.GetFileName(videoPath),
                    desktop.AdapterName, desktop.OutputName, desktop.Bounds, desktop.ColorSpace, Environment.OSVersion.ToString(), Environment.Version.ToString());
                ArtifactIO.WriteJson(Path.Combine(outputDirectory, $"{DraftOutput.ReferenceFileName(checkpoint.Id, region.Id)}.diagnostic.json"), diagnostic);
                generatedRegions.Add(new RegionDefinition
                {
                    Id = region.Id,
                    Rectangle = region.Rectangle,
                    ExpectedText = rawText.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray(),
                    TextSimilarity = region.TextSimilarity,
                    MinimumMeanConfidence = region.MinimumMeanConfidence,
                    PerceptualHashDistance = region.PerceptualHashDistance,
                    Ssim = region.Ssim,
                    ReferenceImage = referenceRelativePath
                });
                Log.Information("Captured {CheckpointId}/{RegionId}: frame {FrameId}, OCR {Duration} ms, text {Text}", checkpoint.Id, region.Id, stable.FrameId, attempt.Duration.TotalMilliseconds, string.Join(" | ", rawText));
            }
            generated.Add(new CheckpointDefinition { Id = checkpoint.Id, TimestampMilliseconds = checkpoint.TimestampMilliseconds, TimingToleranceMilliseconds = checkpoint.TimingToleranceMilliseconds, Regions = generatedRegions });
            if (kind == ToolCommandKind.Validate) break;
        }
        return new FixtureManifest { SchemaVersion = 1, VideoWidth = spec.VideoWidth, VideoHeight = spec.VideoHeight, Checkpoints = generated };
    }

    private static Dictionary<string, Rectangle> BuildCaptureRegions(IEnumerable<GenerationCheckpoint> checkpoints, PixelRectangle contentRectangle) =>
        checkpoints.SelectMany(checkpoint => checkpoint.Regions.Select(region => (Key: CaptureKey(checkpoint.Id, region.Id), Region: region.Rectangle)))
            .ToDictionary(x => x.Key, x => new Rectangle(contentRectangle.Left + x.Region.Left, contentRectangle.Top + x.Region.Top, x.Region.Width, x.Region.Height), StringComparer.Ordinal);

    private static IReadOnlyList<GenerationCheckpoint> SelectCheckpoints(GenerationSpec spec, ToolCommand command)
    {
        if (command.Kind == ToolCommandKind.Validate) return [spec.Checkpoints.First()];
        if (command.CheckpointIds.Count == 0) return spec.Checkpoints.ToArray();
        var selected = command.CheckpointIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return spec.Checkpoints.Where(x => selected.Contains(x.Id)).ToArray();
    }

    private static string ResolveSettingsPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var fullPath = Path.GetFullPath(explicitPath);
            if (!File.Exists(fullPath)) throw new FileNotFoundException("Settings file was not found.", fullPath);
            return fullPath;
        }
        return SettingsLocator.Find(AppContext.BaseDirectory, Environment.CurrentDirectory)
            ?? throw new FileNotFoundException($"No appsettings.json was found. Set {SettingsLocator.EnvironmentVariableName}, place it beside the tool, or create it at the repository root.");
    }

    private static string ResolveOutputDirectory(ToolCommand command)
    {
        if (!string.IsNullOrWhiteSpace(command.OutputDirectory)) return Path.GetFullPath(command.OutputDirectory);
        var root = SettingsLocator.FindRepositoryRoot(Environment.CurrentDirectory) ?? Environment.CurrentDirectory;
        var runId = $"{command.Kind.ToString().ToLowerInvariant()}-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Environment.ProcessId}";
        return Path.Combine(root, "TestResults", "DesktopIntegration", runId);
    }

    private static void EnsureOutputIsNotApprovedFixtureDirectory(string outputDirectory, HarnessSettings settings, string settingsDirectory)
    {
        var approvedDirectory = Path.GetDirectoryName(Resolve(settings.Assets.ManifestPath, settingsDirectory));
        if (approvedDirectory is not null && Path.GetFullPath(outputDirectory).Equals(Path.GetFullPath(approvedDirectory), StringComparison.OrdinalIgnoreCase))
            throw new IOException("Draft output directory must not be the approved fixture directory.");
    }

    private static void EnsureSuccessful(PlaybackResponse response)
    {
        if (response.Error is not null) throw new InvalidOperationException($"Playback host error {response.Error.Code}: {response.Error.Message}");
        if (!response.IsReady) throw new InvalidOperationException($"Playback host returned {response.Status} but was not ready.");
    }

    private static string CaptureKey(string checkpointId, string regionId) => $"{checkpointId}/{regionId}";
    private static string Resolve(string path, string baseDirectory) => Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path));
    private static TimeSpan Milliseconds(int value) => TimeSpan.FromMilliseconds(value);
}

public sealed record ToolRunResult(string SettingsPath, string SpecPath, string VideoPath, string OutputDirectory, string? DraftManifestPath, int CheckpointCount);

public sealed record CheckpointRegionDiagnostic(
    string CheckpointId,
    long CheckpointTimestampMilliseconds,
    long ReportedPlaybackPositionMilliseconds,
    string RegionId,
    Guid FrameId,
    int Width,
    int Height,
    long CaptureDurationMilliseconds,
    long OcrDurationMilliseconds,
    IReadOnlyList<string> RawText,
    IReadOnlyList<string> NormalizedText,
    IReadOnlyList<double> CharacterConfidence,
    double? MeanCharacterConfidence,
    string ModelFileName,
    string ModelSha256,
    string DictionaryFileName,
    string DictionarySha256,
    string VideoFileName,
    string AdapterName,
    string OutputName,
    PixelRectangle OutputBounds,
    string ColorSpace,
    string OperatingSystem,
    string DotNetVersion);
