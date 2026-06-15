using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tests;

public sealed class NativeControlMessageControllerTests
{
    [Fact]
    public void HotKeyMessagesBeforeRegistrationAreIgnored()
    {
        bool registered = false;
        List<Action> dispatcherQueue = [];
        int captures = 0;
        NativeControlMessageController controller = CreateController(
            () => registered,
            dispatcherQueue,
            () => captures++);
        bool handled = false;

        controller.ProcessMessage(
            NativeControlMessageController.WindowMessageHotKey,
            new IntPtr(GlobalHotKeyService.HotKeyId),
            ref handled);
        registered = true;

        Assert.False(handled);
        Assert.Empty(dispatcherQueue);
        Assert.Equal(0, captures);
    }

    [Fact]
    public void RegisteredHotKeyIsSerializedOnTheDispatcher()
    {
        List<Action> dispatcherQueue = [];
        int captures = 0;
        NativeControlMessageController controller = CreateController(
            () => true,
            dispatcherQueue,
            () => captures++);
        bool handled = false;

        controller.ProcessMessage(
            NativeControlMessageController.WindowMessageHotKey,
            new IntPtr(GlobalHotKeyService.HotKeyId),
            ref handled);

        Assert.True(handled);
        Assert.Equal(0, captures);
        Assert.Single(dispatcherQueue)();
        Assert.Equal(1, captures);
    }

    [Fact]
    public void RegisteredHotKeyIsIgnoredUntilStartupIsComplete()
    {
        List<Action> dispatcherQueue = [];
        NativeControlMessageController controller = CreateController(
            () => true,
            dispatcherQueue,
            () => { },
            () => false);
        bool handled = false;

        controller.ProcessMessage(
            NativeControlMessageController.WindowMessageHotKey,
            new IntPtr(GlobalHotKeyService.HotKeyId),
            ref handled);

        Assert.True(handled);
        Assert.Empty(dispatcherQueue);
    }

    [Fact]
    public void DuplicateMessagesQueueInOrderButOnlyOneBeginsWhileBusy()
    {
        List<Action> dispatcherQueue = [];
        CaptureSessionCoordinator sessions = new(() => { });
        sessions.CompleteStartup();
        int accepted = 0;
        NativeControlMessageController controller = CreateController(
            () => true,
            dispatcherQueue,
            () => accepted += sessions.TryBeginCapture() ? 1 : 0);

        SendHotKey(controller);
        SendHotKey(controller);
        Assert.Equal(2, dispatcherQueue.Count);

        dispatcherQueue[0]();
        dispatcherQueue[1]();

        Assert.Equal(1, accepted);
        Assert.Equal(ApplicationSessionState.Capturing, sessions.State);
    }

    [Fact]
    public void BusyHotKeyDoesNotQueueAReplacementCapture()
    {
        List<Action> dispatcherQueue = [];
        CaptureSessionCoordinator sessions = new(() => { });
        sessions.CompleteStartup();
        Assert.True(sessions.TryBeginCapture());
        int accepted = 0;
        NativeControlMessageController controller = CreateController(
            () => true,
            dispatcherQueue,
            () => accepted += sessions.TryBeginCapture() ? 1 : 0,
            () => sessions.State == ApplicationSessionState.Idle);

        SendHotKey(controller);
        Assert.True(sessions.TryCompleteCapture(() => { }));

        Assert.Equal(0, accepted);
        Assert.Equal(ApplicationSessionState.Idle, sessions.State);
        Assert.Empty(dispatcherQueue);
    }

    [Fact]
    public void UnrelatedHotKeyIdIsNotHandled()
    {
        List<Action> dispatcherQueue = [];
        NativeControlMessageController controller = CreateController(
            () => true,
            dispatcherQueue,
            () => { });
        bool handled = false;

        controller.ProcessMessage(
            NativeControlMessageController.WindowMessageHotKey,
            new IntPtr(GlobalHotKeyService.HotKeyId + 1),
            ref handled);

        Assert.False(handled);
        Assert.Empty(dispatcherQueue);
    }

    [Fact]
    public void SessionEndingIsAcknowledgedAndShutdownIsDispatchedOnceConfirmed()
    {
        List<Action> dispatcherQueue = [];
        int shutdowns = 0;
        NativeControlMessageController controller = new(
            () => true,
            () => true,
            dispatcherQueue.Add,
            () => { },
            () => shutdowns++);
        bool queryHandled = false;
        bool cancelledHandled = false;
        bool endingHandled = false;

        IntPtr queryResult = controller.ProcessMessage(
            NativeControlMessageController.WindowMessageQueryEndSession,
            IntPtr.Zero,
            ref queryHandled);
        controller.ProcessMessage(
            NativeControlMessageController.WindowMessageEndSession,
            IntPtr.Zero,
            ref cancelledHandled);
        controller.ProcessMessage(
            NativeControlMessageController.WindowMessageEndSession,
            new IntPtr(1),
            ref endingHandled);

        Assert.True(queryHandled);
        Assert.Equal(new IntPtr(1), queryResult);
        Assert.False(cancelledHandled);
        Assert.True(endingHandled);
        Assert.Equal(0, shutdowns);
        Assert.Single(dispatcherQueue)();
        Assert.Equal(1, shutdowns);
    }

    [Fact]
    public void TaskbarCreatedRestoresTheTrayOnTheDispatcher()
    {
        const int taskbarCreated = 0xC123;
        List<Action> dispatcherQueue = [];
        int restorations = 0;
        NativeControlMessageController controller = new(
            () => true,
            () => true,
            dispatcherQueue.Add,
            () => { },
            () => { },
            taskbarCreated,
            () => restorations++);
        bool handled = false;

        controller.ProcessMessage(taskbarCreated, IntPtr.Zero, ref handled);

        Assert.True(handled);
        Assert.Equal(0, restorations);
        Assert.Single(dispatcherQueue)();
        Assert.Equal(1, restorations);
    }

    private static NativeControlMessageController CreateController(
        Func<bool> registered,
        List<Action> dispatcherQueue,
        Action capture,
        Func<bool>? canRequestCapture = null)
    {
        return new NativeControlMessageController(
            registered,
            canRequestCapture ?? (() => true),
            dispatcherQueue.Add,
            capture,
            () => { });
    }

    private static void SendHotKey(NativeControlMessageController controller)
    {
        bool handled = false;
        controller.ProcessMessage(
            NativeControlMessageController.WindowMessageHotKey,
            new IntPtr(GlobalHotKeyService.HotKeyId),
            ref handled);
        Assert.True(handled);
    }
}
