using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using ScreenCapHelper.Clipboard;
using ScreenCapHelper.Domain;
using ScreenCapHelper.Interop;
using ScreenCapHelper.Lifecycle;
using ScreenCapHelper.Logging;
using ScreenCapHelper.Monitoring;
using ScreenCapHelper.Selection;
using ScreenCapHelper.Tray;
using Serilog;
using WpfApplication = System.Windows.Application;

namespace ScreenCapHelper;

public partial class App : WpfApplication
{
    private const string InstanceMutexName = "Local\\ScreenCapHelper.SelectionOverlay";
    private const int NormalExitCode = 0;
    private const int SecondInstanceExitCode = 2;
    private const int FailureExitCode = 3;

    private readonly ApplicationTerminationGate terminationGate = new();
    private CaptureSessionCoordinator? sessionCoordinator;
    private GlobalHotKeyService? hotKeyService;
    private SingleInstanceMutex? instanceMutex;
    private NativeControlMessageController? messageController;
    private NativeControlMessageWindow? messageWindow;
    private SelectionWindow? selectionWindow;
    private TrayPresentationController? trayController;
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

            int taskbarCreatedMessage = new ShellMessageRegistrar(new ShellMessageNativeApi())
                .RegisterTaskbarCreated();
            messageController = new NativeControlMessageController(
                () => hotKeyService?.IsRegistered == true,
                () => sessionCoordinator.State == ApplicationSessionState.Idle &&
                    trayController?.IsMenuOpen != true,
                action => Dispatcher.BeginInvoke(action, DispatcherPriority.Input),
                RequestCapture,
                () => TryTerminate(NormalExitCode),
                taskbarCreatedMessage,
                () => trayController?.RestoreAfterShellRestart());
            messageWindow = new NativeControlMessageWindow(ProcessControlMessage);
            trayController = new TrayPresentationController(
                new WinFormsTrayView(LoadApplicationIcon()),
                () => sessionCoordinator.State,
                RequestCapture,
                RetryHotKeyRegistration,
                () => TryTerminate(NormalExitCode));
            hotKeyService = new GlobalHotKeyService(
                messageWindow.Handle,
                new GlobalHotKeyNativeApi());

            HotKeyNativeCallResult registration = hotKeyService.Register();
            if (registration.Succeeded)
            {
                Log.Information("Registered Ctrl+Alt+P global hotkey");
            }
            else
            {
                Log.Warning(
                    "Ctrl+Alt+P global hotkey is unavailable. Win32 error: {ErrorCode}",
                    registration.ErrorCode);
            }

            sessionCoordinator.CompleteStartup();
            trayController.CompleteInitialization(registration);
        }
        catch (Exception exception)
        {
            TryTerminateFailure(
                "Could not start screen selection.",
                exception,
                "ScreenCapHelper startup failed");
        }
    }

    internal HotKeyNativeCallResult RetryHotKeyRegistration()
    {
        Dispatcher.VerifyAccess();
        if (hotKeyService is null)
        {
            throw new InvalidOperationException("The global hotkey service is not initialized.");
        }

        HotKeyNativeCallResult result = hotKeyService.RetryRegistration();
        if (result.Succeeded)
        {
            Log.Information("Registered Ctrl+Alt+P global hotkey after explicit retry");
        }
        else
        {
            Log.Warning(
                "Ctrl+Alt+P global hotkey retry failed. Win32 error: {ErrorCode}",
                result.ErrorCode);
        }

        return result;
    }

    private IntPtr ProcessControlMessage(
        IntPtr window,
        int message,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        return messageController?.ProcessMessage(message, wParam, ref handled) ?? IntPtr.Zero;
    }

    private void RequestCapture()
    {
        if (sessionCoordinator?.TryBeginCapture() != true)
        {
            return;
        }

        trayController?.SessionStateChanged();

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
        trayController?.SessionStateChanged();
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
        ReleaseNativeControlSurface();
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

    private void ReleaseNativeControlSurface()
    {
        TrayPresentationController? currentTrayController = trayController;
        trayController = null;

        try
        {
            currentTrayController?.Dispose();
        }
        catch (Exception exception)
        {
            TryLogError(exception, "Tray cleanup failed");
        }

        GlobalHotKeyService? currentHotKeyService = hotKeyService;
        hotKeyService = null;

        if (currentHotKeyService is not null)
        {
            try
            {
                HotKeyNativeCallResult result = currentHotKeyService.ReleaseRegistration();
                if (!result.Succeeded)
                {
                    Log.Warning(
                        "Could not unregister Ctrl+Alt+P global hotkey. Win32 error: {ErrorCode}",
                        result.ErrorCode);
                }
            }
            catch (Exception exception)
            {
                TryLogError(exception, "Global hotkey cleanup failed");
            }
            finally
            {
                currentHotKeyService.Dispose();
            }
        }

        NativeControlMessageWindow? currentMessageWindow = messageWindow;
        messageWindow = null;
        messageController = null;

        try
        {
            currentMessageWindow?.Dispose();
        }
        catch (Exception exception)
        {
            TryLogError(exception, "Native control message window cleanup failed");
        }
    }

    private static System.Drawing.Icon LoadApplicationIcon()
    {
        Uri resourceUri = new("pack://application:,,,/Assets/ScreenCapHelper.ico");
        System.Windows.Resources.StreamResourceInfo resource = GetResourceStream(resourceUri)
            ?? throw new InvalidOperationException("The ScreenCapHelper tray icon resource is unavailable.");

        using Stream stream = resource.Stream;
        using System.Drawing.Icon icon = new(stream);
        return (System.Drawing.Icon)icon.Clone();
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

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        e.Cancel = false;
        TryTerminate(NormalExitCode);
        base.OnSessionEnding(e);
    }
}
