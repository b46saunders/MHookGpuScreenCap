using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

const string usage = """
MHookGpuScreenCap.FrameTransitions

Find pixel transitions in a video crop using ffmpeg and exact frame PTS values from ffprobe.

Usage:
  dotnet run --project tools\MHookGpuScreenCap.FrameTransitions -- [options]

Required:
  --input <video>              Input video path.
  --crop <left,top,width,height>
                               Native-pixel region to compare.

Options:
  --ffmpeg <path>              ffmpeg executable or command name. Default: ffmpeg
  --ffprobe <path>             ffprobe executable or command name. Default: ffprobe
  --pixel-threshold <0-255>    Per-pixel grayscale delta. Default: 12
  --changed-ratio <0-1>        Minimum changed-pixel ratio. Default: 0.002
  --mean-difference <0-255>    Minimum mean absolute difference. Default: 0.25
  --merge-gap-ms <milliseconds>
                               Merge nearby changed frames. Default: 120
  --csv <path>                 Write transition windows as CSV.
  --export-dir <directory>     Export a cropped PNG at each transition start.
  --help                       Show help.

Example:
  dotnet run --project tools\MHookGpuScreenCap.FrameTransitions -- `
    --input .\example-capture.mp4 `
    --crop 10,108,320,50 `
    --csv .\TestResults\frame-transitions.csv `
    --export-dir .\TestResults\frame-transitions
""";

try
{
    var options = Options.Parse(args);
    if (options.ShowHelp)
    {
        Console.WriteLine(usage);
        return 0;
    }

    using var cancellation = new CancellationTokenSource();
    Console.CancelKeyPress += (_, eventArgs) =>
    {
        eventArgs.Cancel = true;
        cancellation.Cancel();
    };

    var detector = new TransitionDetector(options);
    var result = await detector.RunAsync(cancellation.Token);

    Console.WriteLine($"Video: {result.VideoWidth}x{result.VideoHeight}, {result.FrameCount} frames");
    Console.WriteLine($"Crop: {options.Crop.Left},{options.Crop.Top},{options.Crop.Width},{options.Crop.Height}");
    Console.WriteLine($"Changed frames: {result.ChangedFrames.Count}; transition windows: {result.Transitions.Count}");
    Console.WriteLine();
    Console.WriteLine("#  Start PTS       End PTS         Peak mean  Peak changed");

    for (var index = 0; index < result.Transitions.Count; index++)
    {
        var transition = result.Transitions[index];
        Console.WriteLine(
            $"{index + 1,2} {FormatTimestamp(transition.StartSeconds),-15} " +
            $"{FormatTimestamp(transition.EndSeconds),-15} " +
            $"{transition.PeakMeanDifference,9:F3}  {transition.PeakChangedRatio,11:P3}");
    }

    if (options.CsvPath is not null)
    {
        WriteCsv(options.CsvPath, result.Transitions);
        Console.WriteLine($"CSV: {Path.GetFullPath(options.CsvPath)}");
    }

    if (options.ExportDirectory is not null)
    {
        await ExportFramesAsync(options, result.Transitions, cancellation.Token);
        Console.WriteLine($"PNGs: {Path.GetFullPath(options.ExportDirectory)}");
    }

    return 0;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Operation cancelled.");
    return 130;
}
catch (UsageException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine();
    Console.Error.WriteLine(usage);
    return 2;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static string FormatTimestamp(double seconds)
{
    var value = TimeSpan.FromSeconds(seconds);
    return $"{(int)value.TotalHours:00}:{value.Minutes:00}:{value.Seconds:00}.{value.Milliseconds:000}";
}

static void WriteCsv(string path, IReadOnlyList<TransitionWindow> transitions)
{
    var fullPath = Path.GetFullPath(path);
    Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
    using var writer = new StreamWriter(fullPath, false, new UTF8Encoding(false));
    writer.WriteLine("index,start_seconds,start_timestamp,end_seconds,end_timestamp,peak_mean_difference,peak_changed_ratio,changed_frame_count");
    for (var index = 0; index < transitions.Count; index++)
    {
        var transition = transitions[index];
        writer.WriteLine(string.Join(',',
            index + 1,
            transition.StartSeconds.ToString("F6", CultureInfo.InvariantCulture),
            FormatTimestamp(transition.StartSeconds),
            transition.EndSeconds.ToString("F6", CultureInfo.InvariantCulture),
            FormatTimestamp(transition.EndSeconds),
            transition.PeakMeanDifference.ToString("F6", CultureInfo.InvariantCulture),
            transition.PeakChangedRatio.ToString("F6", CultureInfo.InvariantCulture),
            transition.ChangedFrameCount));
    }
}

static async Task ExportFramesAsync(Options options, IReadOnlyList<TransitionWindow> transitions, CancellationToken cancellationToken)
{
    var outputDirectory = Path.GetFullPath(options.ExportDirectory!);
    Directory.CreateDirectory(outputDirectory);

    for (var index = 0; index < transitions.Count; index++)
    {
        var transition = transitions[index];
        var milliseconds = (long)Math.Round(transition.StartSeconds * 1000, MidpointRounding.AwayFromZero);
        var outputPath = Path.Combine(outputDirectory, $"transition-{index + 1:000}-{milliseconds:000000000}.png");
        var arguments = new[]
        {
            "-v", "error",
            "-i", options.InputPath,
            "-ss", transition.StartSeconds.ToString("F6", CultureInfo.InvariantCulture),
            "-map", "0:v:0",
            "-vf", $"crop={options.Crop.Width}:{options.Crop.Height}:{options.Crop.Left}:{options.Crop.Top}:exact=1",
            "-frames:v", "1",
            "-y", outputPath
        };
        await ProcessRunner.RunForExitAsync(options.FfmpegPath, arguments, cancellationToken);
    }
}

internal sealed class TransitionDetector(Options options)
{
    public async Task<DetectionResult> RunAsync(CancellationToken cancellationToken)
    {
        var metadata = await ReadMetadataAsync(cancellationToken);
        ValidateCrop(metadata.Width, metadata.Height);

        var frameSize = checked(options.Crop.Width * options.Crop.Height);
        var startInfo = ProcessRunner.CreateStartInfo(options.FfmpegPath,
        [
            "-v", "error",
            "-i", options.InputPath,
            "-map", "0:v:0",
            "-vf", $"crop={options.Crop.Width}:{options.Crop.Height}:{options.Crop.Left}:{options.Crop.Top}:exact=1,format=gray",
            "-fps_mode", "passthrough",
            "-f", "rawvideo",
            "pipe:1"
        ]);
        startInfo.RedirectStandardOutput = true;

        using var process = ProcessRunner.Start(startInfo);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        var previous = new byte[frameSize];
        var current = new byte[frameSize];
        var changedFrames = new List<ChangedFrame>();
        var frameIndex = 0;

        while (await ReadFrameAsync(process.StandardOutput.BaseStream, current, cancellationToken))
        {
            if (frameIndex >= metadata.Timestamps.Count)
            {
                throw new InvalidDataException("ffmpeg produced more frames than ffprobe reported timestamps.");
            }

            if (frameIndex > 0)
            {
                var metrics = Compare(previous, current, options.PixelThreshold);
                if (metrics.ChangedRatio >= options.ChangedRatio && metrics.MeanDifference >= options.MeanDifference)
                {
                    changedFrames.Add(new ChangedFrame(metadata.Timestamps[frameIndex], metrics.MeanDifference, metrics.ChangedRatio));
                }
            }

            (previous, current) = (current, previous);
            frameIndex++;
        }

        await process.WaitForExitAsync(cancellationToken);
        var error = await errorTask;
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"ffmpeg exited with code {process.ExitCode}: {error.Trim()}");
        }

        if (frameIndex != metadata.Timestamps.Count)
        {
            throw new InvalidDataException($"Frame count mismatch: ffprobe reported {metadata.Timestamps.Count}, ffmpeg produced {frameIndex}.");
        }

        return new DetectionResult(metadata.Width, metadata.Height, frameIndex, changedFrames, Merge(changedFrames));
    }

    private async Task<VideoMetadata> ReadMetadataAsync(CancellationToken cancellationToken)
    {
        var json = await ProcessRunner.RunForOutputAsync(options.FfprobePath,
        [
            "-v", "error",
            "-select_streams", "v:0",
            "-show_entries", "stream=width,height:frame=best_effort_timestamp_time",
            "-of", "json",
            options.InputPath
        ], cancellationToken);

        using var document = JsonDocument.Parse(json);
        var stream = document.RootElement.GetProperty("streams")[0];
        var timestamps = document.RootElement.GetProperty("frames")
            .EnumerateArray()
            .Select(frame => frame.GetProperty("best_effort_timestamp_time").GetString())
            .Select(value => double.Parse(value!, CultureInfo.InvariantCulture))
            .ToArray();

        if (timestamps.Length == 0) throw new InvalidDataException("ffprobe reported no video frames.");
        return new VideoMetadata(stream.GetProperty("width").GetInt32(), stream.GetProperty("height").GetInt32(), timestamps);
    }

    private void ValidateCrop(int videoWidth, int videoHeight)
    {
        if (options.Crop.Left + options.Crop.Width > videoWidth || options.Crop.Top + options.Crop.Height > videoHeight)
        {
            throw new UsageException($"Crop {options.Crop} exceeds video bounds {videoWidth}x{videoHeight}.");
        }
    }

    private static async Task<bool> ReadFrameAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), cancellationToken);
            if (read == 0)
            {
                if (offset == 0) return false;
                throw new EndOfStreamException($"Incomplete raw frame: read {offset} of {buffer.Length} bytes.");
            }
            offset += read;
        }
        return true;
    }

    private static FrameDifference Compare(ReadOnlySpan<byte> previous, ReadOnlySpan<byte> current, int pixelThreshold)
    {
        long totalDifference = 0;
        var changedPixels = 0;
        for (var index = 0; index < current.Length; index++)
        {
            var difference = Math.Abs(current[index] - previous[index]);
            totalDifference += difference;
            if (difference >= pixelThreshold) changedPixels++;
        }
        return new FrameDifference((double)totalDifference / current.Length, (double)changedPixels / current.Length);
    }

    private IReadOnlyList<TransitionWindow> Merge(IReadOnlyList<ChangedFrame> changedFrames)
    {
        if (changedFrames.Count == 0) return [];
        var gapSeconds = options.MergeGapMilliseconds / 1000d;
        var transitions = new List<TransitionWindow>();
        var start = changedFrames[0];
        var end = start;
        var peakMean = start.MeanDifference;
        var peakRatio = start.ChangedRatio;
        var count = 1;

        for (var index = 1; index < changedFrames.Count; index++)
        {
            var frame = changedFrames[index];
            if (frame.TimestampSeconds - end.TimestampSeconds > gapSeconds)
            {
                transitions.Add(new TransitionWindow(start.TimestampSeconds, end.TimestampSeconds, peakMean, peakRatio, count));
                start = frame;
                peakMean = frame.MeanDifference;
                peakRatio = frame.ChangedRatio;
                count = 0;
            }

            end = frame;
            peakMean = Math.Max(peakMean, frame.MeanDifference);
            peakRatio = Math.Max(peakRatio, frame.ChangedRatio);
            count++;
        }

        transitions.Add(new TransitionWindow(start.TimestampSeconds, end.TimestampSeconds, peakMean, peakRatio, count));
        return transitions;
    }
}

internal static class ProcessRunner
{
    public static ProcessStartInfo CreateStartInfo(string executable, IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);
        return startInfo;
    }

    public static Process Start(ProcessStartInfo startInfo)
    {
        try
        {
            return Process.Start(startInfo) ?? throw new InvalidOperationException($"Failed to start {startInfo.FileName}.");
        }
        catch (Win32Exception exception)
        {
            throw new FileNotFoundException($"Could not start '{startInfo.FileName}'. Supply its path explicitly or add it to PATH.", startInfo.FileName, exception);
        }
    }

    public static async Task<string> RunForOutputAsync(string executable, IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        var startInfo = CreateStartInfo(executable, arguments);
        startInfo.RedirectStandardOutput = true;
        using var process = Start(startInfo);
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode != 0) throw new InvalidOperationException($"{executable} exited with code {process.ExitCode}: {error.Trim()}");
        return output;
    }

    public static async Task RunForExitAsync(string executable, IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        var startInfo = CreateStartInfo(executable, arguments);
        using var process = Start(startInfo);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var error = await errorTask;
        if (process.ExitCode != 0) throw new InvalidOperationException($"{executable} exited with code {process.ExitCode}: {error.Trim()}");
    }
}

internal sealed record Options(
    string InputPath,
    CropRectangle Crop,
    string FfmpegPath,
    string FfprobePath,
    int PixelThreshold,
    double ChangedRatio,
    double MeanDifference,
    int MergeGapMilliseconds,
    string? CsvPath,
    string? ExportDirectory,
    bool ShowHelp)
{
    public static Options Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0 || args.Contains("--help", StringComparer.OrdinalIgnoreCase))
        {
            return new Options(string.Empty, default, "ffmpeg", "ffprobe", 12, 0.002, 0.25, 120, null, null, true);
        }

        string? input = null;
        CropRectangle? crop = null;
        var ffmpeg = "ffmpeg";
        var ffprobe = "ffprobe";
        var pixelThreshold = 12;
        var changedRatio = 0.002;
        var meanDifference = 0.25;
        var mergeGapMilliseconds = 120;
        string? csv = null;
        string? exportDirectory = null;

        for (var index = 0; index < args.Count; index++)
        {
            var option = args[index];
            string Value()
            {
                if (++index >= args.Count) throw new UsageException($"Option '{option}' requires a value.");
                return args[index];
            }

            switch (option)
            {
                case "--input": input = Single(input, option, Value()); break;
                case "--crop": crop = CropRectangle.Parse(Value()); break;
                case "--ffmpeg": ffmpeg = Value(); break;
                case "--ffprobe": ffprobe = Value(); break;
                case "--pixel-threshold": pixelThreshold = ParseInt(Value(), option, 0, 255); break;
                case "--changed-ratio": changedRatio = ParseDouble(Value(), option, 0, 1); break;
                case "--mean-difference": meanDifference = ParseDouble(Value(), option, 0, 255); break;
                case "--merge-gap-ms": mergeGapMilliseconds = ParseInt(Value(), option, 0, int.MaxValue); break;
                case "--csv": csv = Single(csv, option, Value()); break;
                case "--export-dir": exportDirectory = Single(exportDirectory, option, Value()); break;
                default: throw new UsageException($"Unknown option '{option}'.");
            }
        }

        if (string.IsNullOrWhiteSpace(input)) throw new UsageException("--input <video> is required.");
        if (!File.Exists(input)) throw new UsageException($"Input video was not found: {Path.GetFullPath(input)}");
        if (crop is null) throw new UsageException("--crop <left,top,width,height> is required.");
        return new Options(Path.GetFullPath(input), crop.Value, ffmpeg, ffprobe, pixelThreshold, changedRatio, meanDifference, mergeGapMilliseconds, csv, exportDirectory, false);
    }

    private static string Single(string? current, string option, string value) =>
        current is null ? value : throw new UsageException($"Option '{option}' may only be supplied once.");

    private static int ParseInt(string value, string option, int minimum, int maximum) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed >= minimum && parsed <= maximum
            ? parsed
            : throw new UsageException($"Option '{option}' must be between {minimum} and {maximum}.");

    private static double ParseDouble(string value, string option, double minimum, double maximum) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && parsed >= minimum && parsed <= maximum
            ? parsed
            : throw new UsageException($"Option '{option}' must be between {minimum} and {maximum}.");
}

internal readonly record struct CropRectangle(int Left, int Top, int Width, int Height)
{
    public static CropRectangle Parse(string value)
    {
        var parts = value.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != 4 || parts.Any(part => !int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)))
        {
            throw new UsageException("--crop must use left,top,width,height integers.");
        }

        var values = parts.Select(part => int.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        if (values[0] < 0 || values[1] < 0 || values[2] <= 0 || values[3] <= 0)
        {
            throw new UsageException("Crop left/top must be non-negative and width/height must be positive.");
        }
        return new CropRectangle(values[0], values[1], values[2], values[3]);
    }

    public override string ToString() => $"{Left},{Top},{Width},{Height}";
}

internal sealed class UsageException(string message) : Exception(message);
internal sealed record VideoMetadata(int Width, int Height, IReadOnlyList<double> Timestamps);
internal readonly record struct FrameDifference(double MeanDifference, double ChangedRatio);
internal sealed record ChangedFrame(double TimestampSeconds, double MeanDifference, double ChangedRatio);
internal sealed record TransitionWindow(double StartSeconds, double EndSeconds, double PeakMeanDifference, double PeakChangedRatio, int ChangedFrameCount);
internal sealed record DetectionResult(int VideoWidth, int VideoHeight, int FrameCount, IReadOnlyList<ChangedFrame> ChangedFrames, IReadOnlyList<TransitionWindow> Transitions);
