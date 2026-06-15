using ScreenCapHelper.Interop;
using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tests;

public sealed class GlobalHotKeyServiceTests
{
    [Fact]
    public void RegistrationUsesTheExactFixedShortcut()
    {
        FakeGlobalHotKeyNativeApi nativeApi = new();
        using GlobalHotKeyService service = new(new IntPtr(123), nativeApi);

        HotKeyNativeCallResult result = service.Register();

        Assert.True(result.Succeeded);
        NativeRegistration call = Assert.Single(nativeApi.Registrations);
        Assert.Equal(new IntPtr(123), call.Window);
        Assert.Equal(GlobalHotKeyService.HotKeyId, call.Id);
        Assert.Equal(
            GlobalHotKeyService.ModControl |
            GlobalHotKeyService.ModAlt |
            GlobalHotKeyService.ModNoRepeat,
            call.Modifiers);
        Assert.Equal(0x50u, call.VirtualKey);
        Assert.Equal(HotKeyRegistrationState.Registered, service.State);
        Assert.Null(service.LastRegistrationError);
    }

    [Fact]
    public void RegistrationFailureIsRecoverableAndDoesNotRetryAutomatically()
    {
        FakeGlobalHotKeyNativeApi nativeApi = new()
        {
            RegisterResults = new Queue<HotKeyNativeCallResult>(
                [new HotKeyNativeCallResult(false, 1409)]),
        };
        using GlobalHotKeyService service = new(new IntPtr(123), nativeApi);

        HotKeyNativeCallResult result = service.Register();

        Assert.False(result.Succeeded);
        Assert.Equal(HotKeyRegistrationState.Unavailable, service.State);
        Assert.Equal(1409, service.LastRegistrationError);
        Assert.Single(nativeApi.Registrations);
    }

    [Fact]
    public void ExplicitRetryCanAcquireAnUnavailableHotKey()
    {
        FakeGlobalHotKeyNativeApi nativeApi = new()
        {
            RegisterResults = new Queue<HotKeyNativeCallResult>(
                [new HotKeyNativeCallResult(false, 1409), HotKeyNativeCallResult.Success]),
        };
        using GlobalHotKeyService service = new(new IntPtr(123), nativeApi);

        Assert.False(service.Register().Succeeded);
        HotKeyNativeCallResult retry = service.RetryRegistration();

        Assert.True(retry.Succeeded);
        Assert.Equal(2, nativeApi.Registrations.Count);
        Assert.True(service.IsRegistered);
        Assert.Null(service.LastRegistrationError);
    }

    [Fact]
    public void RegisterWhileOwnedDoesNotDuplicateTheNativeRegistration()
    {
        FakeGlobalHotKeyNativeApi nativeApi = new();
        using GlobalHotKeyService service = new(new IntPtr(123), nativeApi);

        Assert.True(service.Register().Succeeded);
        Assert.True(service.RetryRegistration().Succeeded);

        Assert.Single(nativeApi.Registrations);
    }

    [Fact]
    public void ReleaseAndDisposeAreIdempotent()
    {
        FakeGlobalHotKeyNativeApi nativeApi = new();
        GlobalHotKeyService service = new(new IntPtr(123), nativeApi);
        Assert.True(service.Register().Succeeded);

        Assert.True(service.ReleaseRegistration().Succeeded);
        Assert.True(service.ReleaseRegistration().Succeeded);
        service.Dispose();
        service.Dispose();

        Assert.Single(nativeApi.Unregistrations);
        Assert.Equal(HotKeyRegistrationState.NotAttempted, service.State);
    }

    [Fact]
    public void FailedUnregisterStillReleasesManagedOwnership()
    {
        FakeGlobalHotKeyNativeApi nativeApi = new()
        {
            UnregisterResult = new HotKeyNativeCallResult(false, 5),
        };
        GlobalHotKeyService service = new(new IntPtr(123), nativeApi);
        Assert.True(service.Register().Succeeded);

        HotKeyNativeCallResult result = service.ReleaseRegistration();
        service.Dispose();

        Assert.False(result.Succeeded);
        Assert.Equal(5, result.ErrorCode);
        Assert.Single(nativeApi.Unregistrations);
        Assert.False(service.IsRegistered);
    }

    [Fact]
    public void DisposeDirectlyUnregistersOnlyOnce()
    {
        FakeGlobalHotKeyNativeApi nativeApi = new();
        GlobalHotKeyService service = new(new IntPtr(123), nativeApi);
        Assert.True(service.Register().Succeeded);

        service.Dispose();
        service.Dispose();

        Assert.Single(nativeApi.Unregistrations);
        Assert.Equal(HotKeyRegistrationState.NotAttempted, service.State);
    }

    private sealed class FakeGlobalHotKeyNativeApi : IGlobalHotKeyNativeApi
    {
        internal Queue<HotKeyNativeCallResult> RegisterResults { get; init; } = new();

        internal HotKeyNativeCallResult UnregisterResult { get; init; } = HotKeyNativeCallResult.Success;

        internal List<NativeRegistration> Registrations { get; } = [];

        internal List<(IntPtr Window, int Id)> Unregistrations { get; } = [];

        public HotKeyNativeCallResult RegisterHotKey(
            IntPtr window,
            int id,
            uint modifiers,
            uint virtualKey)
        {
            Registrations.Add(new NativeRegistration(window, id, modifiers, virtualKey));
            return RegisterResults.TryDequeue(out HotKeyNativeCallResult result)
                ? result
                : HotKeyNativeCallResult.Success;
        }

        public HotKeyNativeCallResult UnregisterHotKey(IntPtr window, int id)
        {
            Unregistrations.Add((window, id));
            return UnregisterResult;
        }
    }

    private readonly record struct NativeRegistration(
        IntPtr Window,
        int Id,
        uint Modifiers,
        uint VirtualKey);
}
