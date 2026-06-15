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
    private readonly ApplicationTerminationGate terminationGate = new();
    private readonly IApplicationErrorDialogService errorDialog = new WpfApplicationErrorDialogService();
    private readonly FinalCleanupCoordinator finalCleanup;
    private CancellationTokenSource? captureCancellation;
    private CaptureFailureController? captureFailureController;
    private CaptureSessionCoordinator? sessionCoordinator;
    private GlobalHotKeyService? hotKeyService;
    private SingleInstanceMutex? instanceMutex;
    private NativeControlMessageController? messageController;
    private NativeControlMessageWindow? messageWindow;
    private SelectionWindow? selectionWindow;
    private TrayPresentationController? trayController;
    private bool exceptionHandlersInstalled;

    public App()
    {
        finalCleanup = new FinalCleanupCoordinator(
            (exception, message) => TryLogError(exception, message));
    }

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
                TryTerminate(ApplicationExitCodes.DuplicateInstance);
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
                () => TryTerminate(ApplicationExitCodes.Normal),
                taskbarCreatedMessage,
                () => trayController?.RestoreAfterShellRestart());
            messageWindow = new NativeControlMessageWindow(ProcessControlMessage);
            trayController = new TrayPresentationController(
                new WinFormsTrayView(LoadApplicationIcon()),
                () => sessionCoordinator.State,
                RequestCapture,
                RetryHotKeyRegistration,
                () => TryTerminate(ApplicationExitCodes.Normal));
            captureFailureController = new CaptureFailureController(
                sessionCoordinator,
                CleanupCaptureResources,
                () => trayController?.SessionStateChanged(),
                () => trayController?.ShowCaptureStartFailure(),
                errorDialog,
                (exception, message) => TryLogError(exception, message));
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
        captureCancellation = new CancellationTokenSource();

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
            TryLogError(exception, "ScreenCapHelper capture startup failed");
            captureFailureController?.RecoverCaptureStartFailure();
        }
    }

    private async void HandleSelectionCompleted(object? sender, SelectionCompletedEventArgs args)
    {
        if (sessionCoordinator?.TryClaimCaptureTerminal() != true)
        {
            return;
        }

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
            CancellationToken cancellationToken = captureCancellation?.Token ?? CancellationToken.None;
            ClipboardRetryResult result = await clipboardWriter.WriteTextAsync(json, cancellationToken);
            if (result.Succeeded)
            {
                Log.Information("Clipboard write succeeded after {Attempts} attempt(s)", result.Attempts);
                CompleteCaptureSession();
                return;
            }

            TryLogError(
                result.LastException,
                "Clipboard write failed after {Attempts} attempt(s). JSON: {ClipboardJson}",
                result.Attempts,
                json);
            captureFailureController?.ReportClipboardFailure(
                $"Could not copy the selection to the clipboard.\n\n{json}");
        }
        catch (OperationCanceledException) when (
            sessionCoordinator?.State == ApplicationSessionState.Exiting)
        {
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
        if (sessionCoordinator?.TryClaimCaptureTerminal() != true)
        {
            return;
        }

        Log.Information("Selection cancelled: {Reason}", args.Reason);
        Dispatcher.BeginInvoke(CompleteCaptureSession, DispatcherPriority.Send);
    }

    private void CompleteCaptureSession()
    {
        if (sessionCoordinator?.TryCompleteCapture(CleanupCaptureResources) == true)
        {
            trayController?.SessionStateChanged();
        }
    }

    private void CleanupCaptureResources()
    {
        CleanupSelectionWindow();
        CancellationTokenSource? cancellation = captureCancellation;
        captureCancellation = null;

        try
        {
            cancellation?.Dispose();
        }
        catch (Exception exception)
        {
            TryLogError(exception, "Capture cancellation resource cleanup failed");
        }
    }

    private void CleanupSelectionWindow()
    {
        SelectionWindow? window = selectionWindow;
        if (window is null)
        {
            return;
        }

        selectionWindow = null;

        try
        {
            window.SelectionCompleted -= HandleSelectionCompleted;
            window.SelectionCancelled -= HandleSelectionCancelled;
            window.ReleaseMouseCapture();
            window.CloseForSessionCleanup();
        }
        catch (Exception exception)
        {
            TryLogError(exception, "Selection overlay cleanup failed");
        }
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
        if (!terminationGate.TrySelect(ApplicationExitCodes.FatalFailure))
        {
            return;
        }

        TryLogError(exception, logMessageTemplate, logPropertyValues);
        RunTerminationOnDispatcher(ApplicationExitCodes.FatalFailure, dialogMessage);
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
            try
            {
                CompleteTermination(exitCode, null);
            }
            finally
            {
                Environment.Exit(exitCode);
            }
        }
    }

    private void CompleteTermination(int exitCode, string? dialogMessage)
    {
        if (!finalCleanup.Run(
            new FinalCleanupStep("Application state cleanup failed", BeginFinalExit),
            new FinalCleanupStep("Capture cancellation failed", CancelActiveCapture),
            new FinalCleanupStep("Application-owned dialog cleanup failed", errorDialog.Close),
            new FinalCleanupStep("Selection overlay cleanup failed", CleanupCaptureResources),
            new FinalCleanupStep("Exception-handler cleanup failed", RemoveExceptionHandlers),
            new FinalCleanupStep("Global hotkey cleanup failed", ReleaseHotKey),
            new FinalCleanupStep("Tray cleanup failed", ReleaseTray),
            new FinalCleanupStep("Native control message window cleanup failed", ReleaseMessageWindow),
            new FinalCleanupStep("Failure dialog could not be displayed", () => TryShowFailureDialog(dialogMessage)),
            new FinalCleanupStep("Logging shutdown failed", () => TryCloseLogging(exitCode)),
            new FinalCleanupStep("Mutex cleanup failed", ReleaseMutex)))
        {
            return;
        }

        try
        {
            Shutdown(exitCode);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"ScreenCapHelper shutdown failed: {exception}");
        }
    }

    private void BeginFinalExit()
    {
        _ = sessionCoordinator?.BeginExit();
        trayController?.SessionStateChanged();
    }

    private void CancelActiveCapture()
    {
        captureCancellation?.Cancel();
    }

    private void ReleaseHotKey()
    {
        GlobalHotKeyService? currentHotKeyService = hotKeyService;
        hotKeyService = null;
        if (currentHotKeyService is null)
        {
            return;
        }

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
        finally
        {
            currentHotKeyService.Dispose();
        }
    }

    private void ReleaseTray()
    {
        TrayPresentationController? currentTrayController = trayController;
        trayController = null;
        currentTrayController?.Dispose();
    }

    private void ReleaseMessageWindow()
    {
        NativeControlMessageWindow? currentMessageWindow = messageWindow;
        messageWindow = null;
        messageController = null;
        currentMessageWindow?.Dispose();
    }

    private void ReleaseMutex()
    {
        SingleInstanceMutex? currentMutex = instanceMutex;
        instanceMutex = null;
        currentMutex?.Dispose();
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

    private void TryShowFailureDialog(string? message)
    {
        if (message is null)
        {
            return;
        }

        try
        {
            errorDialog.Show(message);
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
        Debug.WriteLine($"ScreenCapHelper error: {messageTemplate} {exception}");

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
        int exitCode = terminationGate.SelectedExitCode ?? e.ApplicationExitCode;
        _ = finalCleanup.Run(
            new FinalCleanupStep("Application state cleanup failed", BeginFinalExit),
            new FinalCleanupStep("Capture cancellation failed", CancelActiveCapture),
            new FinalCleanupStep("Application-owned dialog cleanup failed", errorDialog.Close),
            new FinalCleanupStep("Selection overlay cleanup failed", CleanupCaptureResources),
            new FinalCleanupStep("Exception-handler cleanup failed", RemoveExceptionHandlers),
            new FinalCleanupStep("Global hotkey cleanup failed", ReleaseHotKey),
            new FinalCleanupStep("Tray cleanup failed", ReleaseTray),
            new FinalCleanupStep("Native control message window cleanup failed", ReleaseMessageWindow),
            new FinalCleanupStep("Logging shutdown failed", () => TryCloseLogging(exitCode)),
            new FinalCleanupStep("Mutex cleanup failed", ReleaseMutex));

        base.OnExit(e);
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        e.Cancel = false;
        TryTerminate(ApplicationExitCodes.Normal);
        base.OnSessionEnding(e);
    }
}
