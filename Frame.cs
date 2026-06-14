namespace MHookGpuScreenCap;

public readonly struct Frame
{
    public byte[] Buffer { get; }
    public Guid FrameId { get; }
    public int Width { get; }
    public int Height { get; }

    public Frame(byte[] buffer, Guid frameId, int width, int height)
    {
        Buffer = buffer;
        FrameId = frameId;
        Width = width;
        Height = height;
    }
}
