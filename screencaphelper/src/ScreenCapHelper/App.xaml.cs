using System.Diagnostics;
using System.Windows;
using ScreenCapHelper.Clipboard;
using ScreenCapHelper.Domain;
using ScreenCapHelper.Logging;
using ScreenCapHelper.Monitoring;
using ScreenCapHelper.Selection;
using Serilog;

namespace ScreenCapHelper;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        LogBootstrapResult logResult = LogBootstrapper.Configure();
        if (!logResult.Succeeded)
        {
            Debug.WriteLine($"ScreenCapHelper logging unavailable: {logResult.Exception}");
        }

        try
        {
            Log.Information("ScreenCapHelper starting. Active log: {LogPath}", logResult.ActiveLogPath);
            MonitorSnapshot monitor = new MonitorService().GetMonitorAtCursor();
            Log.Information(
                "Pointer monitor {DeviceName} has physical bounds ({X},{Y},{Width},{Height}) and DPI ({DpiX},{DpiY})",
                monitor.DeviceName,
                monitor.Bounds.X,
                monitor.Bounds.Y,
                monitor.Bounds.Width,
                monitor.Bounds.Height,
                monitor.DpiX,
                monitor.DpiY);
            Debug.WriteLine(
                $"ScreenCapHelper monitor: {monitor.DeviceName} " +
                $"bounds=({monitor.Bounds.X},{monitor.Bounds.Y},{monitor.Bounds.Width},{monitor.Bounds.Height}) " +
                $"dpi=({monitor.DpiX},{monitor.DpiY})");

            SelectionWindow window = new(monitor);
            ClipboardWriter clipboardWriter = new(Dispatcher);
            window.SelectionCompleted += async (_, args) =>
            {
                try
                {
                    await CompleteSelectionAsync(window, clipboardWriter, args.Selection);
                }
                catch (Exception exception)
                {
                    Log.Error(exception, "Unexpected selection completion failure");
                    Environment.ExitCode = 3;
                    window.Close();
                    Shutdown(3);
                }
            };
            window.SelectionCancelled += (_, args) =>
            {
                Log.Information("Selection cancelled: {Reason}", args.Reason);
                window.Close();
                Shutdown();
            };
            window.Show();
            window.Activate();
            window.Focus();
        }
        catch (Exception exception)
        {
            Log.Error(exception, "ScreenCapHelper monitor discovery failed");
            Debug.WriteLine($"ScreenCapHelper monitor discovery failed: {exception}");
            Shutdown();
        }
    }

    private async Task CompleteSelectionAsync(
        SelectionWindow window,
        ClipboardWriter clipboardWriter,
        SelectionResult selection)
    {
        string json = SelectionJsonSerializer.Serialize(selection);
        ClipboardRetryResult result;

        try
        {
            Log.Information(
                "Selection completed at ({X},{Y}) with size ({Width},{Height})",
                selection.X,
                selection.Y,
                selection.Width,
                selection.Height);

            result = await clipboardWriter.WriteTextAsync(json);
        }
        catch (Exception exception)
        {
            result = new ClipboardRetryResult(false, 0, exception);
        }

        if (result.Succeeded)
        {
            Log.Information("Clipboard write succeeded after {Attempts} attempt(s)", result.Attempts);
            window.Close();
            Shutdown();
            return;
        }

        Log.Error(
            result.LastException,
            "Clipboard write failed after {Attempts} attempt(s). JSON: {ClipboardJson}",
            result.Attempts,
            json);

        try
        {
            MessageBox.Show(
                window,
                $"Could not copy the selection to the clipboard.\n\n{json}",
                "ScreenCapHelper",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch (Exception exception)
        {
            Log.Error(exception, "Clipboard failure dialog could not be displayed");
        }
        finally
        {
            window.Close();
            Environment.ExitCode = 3;
            Shutdown(3);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            Log.Information("ScreenCapHelper shutting down");
            Log.CloseAndFlush();
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"ScreenCapHelper logging shutdown failed: {exception}");
        }

        base.OnExit(e);
    }
}
