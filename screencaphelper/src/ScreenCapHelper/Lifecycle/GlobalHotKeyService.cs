using ScreenCapHelper.Interop;

namespace ScreenCapHelper.Lifecycle;

internal sealed class GlobalHotKeyService(
    IntPtr window,
    IGlobalHotKeyNativeApi nativeApi) : IDisposable
{
    internal const int HotKeyId = 0x5343;
    internal const uint ModAlt = 0x0001;
    internal const uint ModControl = 0x0002;
    internal const uint ModNoRepeat = 0x4000;
    internal const uint Modifiers = ModControl | ModAlt | ModNoRepeat;
    internal const uint VirtualKeyP = 0x50;

    private readonly IntPtr window = window != IntPtr.Zero
        ? window
        : throw new ArgumentException("A native window handle is required.", nameof(window));
    private readonly IGlobalHotKeyNativeApi nativeApi = nativeApi
        ?? throw new ArgumentNullException(nameof(nativeApi));
    private bool disposed;

    internal HotKeyRegistrationState State { get; private set; }

    internal int? LastRegistrationError { get; private set; }

    internal bool IsRegistered => State == HotKeyRegistrationState.Registered;

    internal HotKeyNativeCallResult Register()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (IsRegistered)
        {
            return HotKeyNativeCallResult.Success;
        }

        HotKeyNativeCallResult result = nativeApi.RegisterHotKey(
            window,
            HotKeyId,
            Modifiers,
            VirtualKeyP);

        State = result.Succeeded
            ? HotKeyRegistrationState.Registered
            : HotKeyRegistrationState.Unavailable;
        LastRegistrationError = result.Succeeded ? null : result.ErrorCode;
        return result;
    }

    internal HotKeyNativeCallResult RetryRegistration()
    {
        return Register();
    }

    internal HotKeyNativeCallResult ReleaseRegistration()
    {
        if (!IsRegistered)
        {
            return HotKeyNativeCallResult.Success;
        }

        HotKeyNativeCallResult result = nativeApi.UnregisterHotKey(window, HotKeyId);
        State = HotKeyRegistrationState.NotAttempted;
        LastRegistrationError = null;
        return result;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        _ = ReleaseRegistration();
    }
}
