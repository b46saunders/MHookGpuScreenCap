namespace ScreenCapHelper.Domain;

public readonly record struct DpiTransform
{
    private const double DefaultDpi = 96.0;

    public DpiTransform(double dpiX, double dpiY)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpiX);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpiY);

        DpiX = dpiX;
        DpiY = dpiY;
    }

    public double DpiX { get; }

    public double DpiY { get; }

    public double PhysicalToDipX(double physicalPixels) => physicalPixels * DefaultDpi / DpiX;

    public double PhysicalToDipY(double physicalPixels) => physicalPixels * DefaultDpi / DpiY;

    public int DipToPhysicalX(double dip) => checked((int)Math.Round(dip * DpiX / DefaultDpi, MidpointRounding.AwayFromZero));

    public int DipToPhysicalY(double dip) => checked((int)Math.Round(dip * DpiY / DefaultDpi, MidpointRounding.AwayFromZero));
}
