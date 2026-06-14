namespace MHookGpuScreenCap;

public interface IFrameProvider : IDisposable
{
    void Start();
    void Stop();
    Frame GetFrame(string regionKey);
}
