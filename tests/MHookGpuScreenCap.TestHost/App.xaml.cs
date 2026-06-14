using System.Windows;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace MHookGpuScreenCap.TestHost;

public partial class App : Application
{
    private WebApplication? _server;

    protected override async void OnStartup(StartupEventArgs e)
    {
        var logPath = LogBootstrapper.Configure();
        Log.Information("Test host starting. Active log: {LogPath}", logPath);
        base.OnStartup(e);
        try
        {
            var endpoint = HostArguments.ParseEndpoint(e.Args);
            var window = new MainWindow();
            var controller = new PlaybackController(window, Dispatcher, RequestShutdownAsync);
            window.Show();

            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [], ContentRootPath = AppContext.BaseDirectory });
            builder.WebHost.ConfigureKestrel(options => options.Listen(
                System.Net.IPAddress.Loopback,
                endpoint.Port,
                listen => listen.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2));
            builder.Services.AddSingleton(controller);
            builder.Services.AddMagicOnion();
            _server = builder.Build();
            _server.MapMagicOnionService();
            await _server.StartAsync();
            Log.Information("MagicOnion server listening on {Endpoint}", endpoint);
        }
        catch (Exception exception)
        {
            Log.Fatal(exception, "Test host startup failed");
            Shutdown(2);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_server is not null)
        {
            _server.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        Log.Information("Test host shutting down");
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private async Task RequestShutdownAsync()
    {
        await Task.Delay(200);
        if (_server is not null)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try { await _server.StopAsync(timeout.Token); }
            catch (Exception exception) { Log.Warning(exception, "MagicOnion server stop failed"); }
        }
        await Dispatcher.InvokeAsync(() => Shutdown(0));
    }
}
