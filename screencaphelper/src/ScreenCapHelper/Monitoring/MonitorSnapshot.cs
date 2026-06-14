using ScreenCapHelper.Domain;

namespace ScreenCapHelper.Monitoring;

public sealed record MonitorSnapshot(
    string DeviceName,
    PhysicalBounds Bounds,
    uint DpiX,
    uint DpiY)
{
    public DpiTransform DpiTransform => new(DpiX, DpiY);
}
