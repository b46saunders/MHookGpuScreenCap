using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using ScreenCapHelper.Clipboard;
using ScreenCapHelper.Domain;
using ScreenCapHelper.Lifecycle;
using ScreenCapHelper.Logging;
using ScreenCapHelper.Monitoring;
using ScreenCapHelper.Selection;
using Serilog;

namespace ScreenCapHelper;

public partial class App : Application
{
    private const string InstanceMutexName = "Local\\ScreenCapHelper.SelectionOverlay";
    private const int SecondInstanceExitCode = 2;
    private const int FailureExitCode = 3;

    private readonly ApplicationTerminationGate terminationGate = new();
    private CaptureSessionCoordinator? sessionCoordinator;
    private SingleInstanceMutex? instanceMutex;
    private SelectionWindow? selectionWindow;
    private bool exceptionHandlersInstalled;
    private bool cleanupCompleted;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        LogBootstrapResult logResult = LogBootstrapper.Configure();
        if (!logResult.Succeeded)
        {
            Debug.WriteLine($"ScreenCapHelper logging unavailable: {logResult.Exception}");
        }

        InstallExceptionHandlers();
        sessionCoordinator = new CaptureSessionCoordinator(Dispatcher.VerifyAccess);

        try
        {
            Log.Information("ScreenCapHelper starting. Active log: {LogPath}", logResult.ActiveLogPath);
            instanceMutex = SingleInstanceMutex.TryAcquire(InstanceMutexName);
            if (instanceMutex is null)
            {
                Log.Information("Another ScreenCapHelper instance is already active");
                TryTerminate(SecondInstanceExitCode);
                return;
            }

            sessionCoordinator.CompleteStartup();

            // Phase 2 replaces this single startup request with the resident hotkey control surface.
            Dispatcher.BeginInvoke(RequestCapture, DispatcherPriority.ApplicationIdle);
        }
        catch (Exception exception)
        {
            TryTerminateFailure(
                "Could not start screen selection.",
                exception,
                "ScreenCapHelper startup failed");
        }
    }

    private void RequestCapture()
    {
        if (sessionCoordinator?.TryBeginCapture() != true)
        {
            return;
        }

        try
        {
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

            selectionWindow = new SelectionWindow(monitor);
            selectionWindow.SelectionCompleted += HandleSelectionCompleted;
            selectionWindow.SelectionCancelled += HandleSelectionCancelled;
            selectionWindow.Show();
            selectionWindow.Activate();
            selectionWindow.Focus();
        }
        catch (Exception exception)
        {
            TryTerminateFailure(
                "Could not start screen selection.",
                exception,
                "ScreenCapHelper capture startup failed");
        }
    }

    private async void HandleSelectionCompleted(object? sender, SelectionCompletedEventArgs args)
    {
        string json = SelectionJsonSerializer.Serialize(args.Selection);

        try
        {
            Log.Information(
                "Selection completed at ({X},{Y}) with size ({Width},{Height})",
                args.Selection.X,
                args.Selection.Y,
                args.Selection.Width,
                args.Selection.Height);

            ClipboardWriter clipboardWriter = new(Dispatcher);
            ClipboardRetryResult result = await clipboardWriter.WriteTextAsync(json);
            if (result.Succeeded)
            {
                Log.Information("Clipboard write succeeded after {Attempts} attempt(s)", result.Attempts);
                CompleteCaptureSession();
                return;
            }

            TryTerminateFailure(
                $"Could not copy the selection to the clipboard.\n\n{json}",
                result.LastException,
                "Clipboard write failed after {Attempts} attempt(s). JSON: {ClipboardJson}",
                result.Attempts,
                json);
        }
        catch (Exception exception)
        {
            TryTerminateFailure(
                "ScreenCapHelper encountered an unexpected error.",
                exception,
                "Unexpected selection completion failure");
        }
    }

    private void HandleSelectionCancelled(object? sender, SelectionCancelledEventArgs args)
    {
        Log.Information("Selection cancelled: {Reason}", args.Reason);
        Dispatcher.BeginInvoke(CompleteCaptureSession, DispatcherPriority.Send);
    }

    private void CompleteCaptureSession()
    {
        sessionCoordinator?.CompleteCapture(CleanupSelectionWindow);
    }

    private void CleanupSelectionWindow()
    {
        SelectionWindow? window = selectionWindow;
        if (window is null)
        {
            return;
        }

        window.SelectionCompleted -= HandleSelectionCompleted;
        window.SelectionCancelled -= HandleSelectionCancelled;
        window.ReleaseMouseCapture();
        window.CloseForSessionCleanup();
        selectionWindow = null;
    }

    private void InstallExceptionHandlers()
    {
        DispatcherUnhandledException += HandleDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += HandleUnobservedTaskException;
        AppDomain.CurrentDomain.UnhandledException += HandleProcessUnhandledException;
        exceptionHandlersInstalled = true;
    }

    private void RemoveExceptionHandlers()
    {
        if (!exceptionHandlersInstalled)
        {
            return;
        }

        DispatcherUnhandledException -= HandleDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException -= HandleUnobservedTaskException;
        AppDomain.CurrentDomain.UnhandledException -= HandleProcessUnhandledException;
        exceptionHandlersInstalled = false;
    }

    private void HandleDispatcherUnhandledException(
        object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        TryTerminateFailure(
            "ScreenCapHelper encountered an unexpected error.",
            e.Exception,
            "Unhandled dispatcher exception");
        e.Handled = terminationGate.SelectedExitCode is not null;
    }

    private void HandleUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        TryTerminateFailure(
            "ScreenCapHelper encountered an unexpected error.",
            e.Exception,
            "Unobserved task exception");
        e.SetObserved();
    }

    private void HandleProcessUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        Exception exception = e.ExceptionObject as Exception
            ?? new InvalidOperationException("A non-exception object reached the process exception handler.");

        TryTerminateFailure(
            "ScreenCapHelper encountered an unexpected error.",
            exception,
            "Unhandled process exception. Process terminating: {IsTerminating}",
            e.IsTerminating);
    }

    private void TryTerminateFailure(
        string dialogMessage,
        Exception? exception,
        string logMessageTemplate,
        params object?[] logPropertyValues)
    {
        if (!terminationGate.TrySelect(FailureExitCode))
        {
            return;
        }

        TryLogError(exception, logMessageTemplate, logPropertyValues);
        RunTerminationOnDispatcher(FailureExitCode, dialogMessage);
    }

    private void TryTerminate(int exitCode)
    {
        if (!terminationGate.TrySelect(exitCode))
        {
            return;
        }

        RunTerminationOnDispatcher(exitCode, null);
    }

    private void RunTerminationOnDispatcher(int exitCode, string? dialogMessage)
    {
        Environment.ExitCode = exitCode;

        if (Dispatcher.CheckAccess())
        {
            CompleteTermination(exitCode, dialogMessage);
            return;
        }

        try
        {
            Dispatcher.Invoke(
                () => CompleteTermination(exitCode, dialogMessage),
                DispatcherPriority.Send,
                CancellationToken.None,
                TimeSpan.FromSeconds(2));
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"ScreenCapHelper dispatcher cleanup failed: {exception}");
            CompleteNonUiCleanup(exitCode);
        }
    }

    private void CompleteTermination(int exitCode, string? dialogMessage)
    {
        if (cleanupCompleted)
        {
            return;
        }

        cleanupCompleted = true;
        _ = sessionCoordinator?.BeginExit();

        try
        {
            if (dialogMessage is not null)
            {
                TryShowFailureDialog(dialogMessage);
            }

            CleanupSelectionWindow();
        }
        catch (Exception exception)
        {
            TryLogError(exception, "Selection overlay cleanup failed");
        }
        finally
        {
            selectionWindow = null;
        }

        CompleteNonUiCleanup(exitCode);
    }

    private void CompleteNonUiCleanup(int exitCode)
    {
        cleanupCompleted = true;
        ReleaseNonUiResources(exitCode);

        try
        {
            Shutdown(exitCode);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"ScreenCapHelper shutdown failed: {exception}");
        }
    }

    private void ReleaseNonUiResources(int exitCode)
    {
        RemoveExceptionHandlers();
        TryCloseLogging(exitCode);

        try
        {
            instanceMutex?.Dispose();
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"ScreenCapHelper mutex cleanup failed: {exception}");
        }
        finally
        {
            instanceMutex = null;
        }
    }

    private void TryShowFailureDialog(string message)
    {
        try
        {
            if (selectionWindow is null)
            {
                MessageBox.Show(
                    message,
                    "ScreenCapHelper",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            else
            {
                MessageBox.Show(
                    selectionWindow,
                    message,
                    "ScreenCapHelper",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        catch (Exception exception)
        {
            TryLogError(exception, "Failure dialog could not be displayed");
        }
    }

    private static void TryLogError(
        Exception? exception,
        string messageTemplate,
        params object?[] propertyValues)
    {
        try
        {
            Log.Error(exception, messageTemplate, propertyValues);
        }
        catch (Exception loggingException)
        {
            Debug.WriteLine($"ScreenCapHelper logging failed: {loggingException}");
        }
    }

    private static void TryCloseLogging(int exitCode)
    {
        try
        {
            Log.Information("ScreenCapHelper shutting down with exit code {ExitCode}", exitCode);
            Log.CloseAndFlush();
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"ScreenCapHelper logging shutdown failed: {exception}");
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (!cleanupCompleted)
        {
            cleanupCompleted = true;
            _ = sessionCoordinator?.BeginExit();
            ReleaseNonUiResources(terminationGate.SelectedExitCode ?? e.ApplicationExitCode);
        }

        base.OnExit(e);
    }
}
