using System.Threading;

namespace ScreenCapHelper.Lifecycle;

internal sealed class SingleInstanceMutex : IDisposable
{
    private readonly Mutex mutex;
    private bool ownsMutex;
    private bool disposed;

    private SingleInstanceMutex(Mutex mutex)
    {
        this.mutex = mutex;
        ownsMutex = true;
    }

    public static SingleInstanceMutex? TryAcquire(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Mutex mutex = new(false, name);
        bool acquired;

        try
        {
            acquired = mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            acquired = true;
        }

        if (acquired)
        {
            return new SingleInstanceMutex(mutex);
        }

        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;

        if (ownsMutex)
        {
            try
            {
                mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Ownership can already be lost during exceptional process teardown.
            }

            ownsMutex = false;
        }

        mutex.Dispose();
    }
}
