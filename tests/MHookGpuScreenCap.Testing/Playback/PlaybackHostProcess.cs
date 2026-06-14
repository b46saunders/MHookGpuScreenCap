using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Grpc.Core;
using MHookGpuScreenCap.Contracts;

namespace MHookGpuScreenCap.Testing.Playback;

public sealed class PlaybackHostProcess : IAsyncDisposable
{
    private readonly Process _process;
    private readonly Task _stdoutPump;
    private readonly Task _stderrPump;
    private readonly object _diagnosticLock = new();
    private readonly List<string> _diagnostics = [];
    private bool _disposed;

    private PlaybackHostProcess(Process process, Uri endpoint, string logPath)
    {
        _process = process;
        Endpoint = endpoint;
        LogPath = logPath;
        Client = new PlaybackHostClient(endpoint, () => AllowSetForegroundWindow(process.Id));
        _stdoutPump = PumpAsync(process.StandardOutput, "stdout");
        _stderrPump = PumpAsync(process.StandardError, "stderr");
    }

    public Uri Endpoint { get; }
    public string LogPath { get; }
    public PlaybackHostClient Client { get; }
    public bool HasExited => _process.HasExited;
    public int ProcessId => _process.Id;

    public static async Task<PlaybackHostProcess> StartAsync(string executablePath, TimeSpan startupTimeout, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(executablePath)) throw new FileNotFoundException("Playback host executable was not found.", executablePath);
        var endpoint = AllocateEndpoint();
        var startInfo = new ProcessStartInfo(executablePath)
        {
            Arguments = $"--endpoint {endpoint}",
            WorkingDirectory = Path.GetDirectoryName(executablePath)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Playback host process did not start.");
        AllowSetForegroundWindow(process.Id);
        var logPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(executablePath)!, "..", "logoutput", "log-latest.txt"));
        var host = new PlaybackHostProcess(process, endpoint, logPath);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(startupTimeout);
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();
                if (process.HasExited) throw new InvalidOperationException($"Playback host exited during startup with code {process.ExitCode}.{Environment.NewLine}{host.GetDiagnostics()}");
                try
                {
                    await host.Client.GetStateAsync(TimeSpan.FromMilliseconds(500), timeout.Token);
                    return host;
                }
                catch (RpcException exception) when (exception.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded) { }
                await Task.Delay(50, timeout.Token);
            }
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    public string GetDiagnostics()
    {
        lock (_diagnosticLock)
        {
            var output = string.Join(Environment.NewLine, _diagnostics.TakeLast(100));
            return $"Host log: {LogPath}{Environment.NewLine}{output}";
        }
    }

    public string? CopyActiveLog(string destinationDirectory)
    {
        if (!File.Exists(LogPath)) return null;
        Directory.CreateDirectory(destinationDirectory);
        var destination = Path.Combine(destinationDirectory, $"host-{ProcessId}-log-latest.txt");
        File.Copy(LogPath, destination, overwrite: true);
        return destination;
    }

    public async Task StopAsync(TimeSpan cleanupTimeout)
    {
        if (_process.HasExited) return;
        try
        {
            await Client.ShutdownAsync(cleanupTimeout);
            using var timeout = new CancellationTokenSource(cleanupTimeout);
            await _process.WaitForExitAsync(timeout.Token);
        }
        catch (Exception) when (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            using var timeout = new CancellationTokenSource(cleanupTimeout);
            await _process.WaitForExitAsync(timeout.Token);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await StopAsync(TimeSpan.FromSeconds(3));
        await Client.DisposeAsync();
        await Task.WhenAll(_stdoutPump, _stderrPump);
        _process.Dispose();
    }

    private async Task PumpAsync(StreamReader reader, string stream)
    {
        while (await reader.ReadLineAsync() is { } line)
        {
            lock (_diagnosticLock) _diagnostics.Add($"[{stream}] {line}");
        }
    }

    private static Uri AllocateEndpoint()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        return new Uri($"http://127.0.0.1:{port}");
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);
}
