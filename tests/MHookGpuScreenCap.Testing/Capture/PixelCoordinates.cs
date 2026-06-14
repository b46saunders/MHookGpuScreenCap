using MHookGpuScreenCap.Contracts;

namespace MHookGpuScreenCap.Testing.Capture;

public static class PixelCoordinates
{
    public static PixelRectangle Translate(PixelRectangle contentRectangle, PixelRectangle relativeRectangle) => new(
        contentRectangle.Left + relativeRectangle.Left,
        contentRectangle.Top + relativeRectangle.Top,
        relativeRectangle.Width,
        relativeRectangle.Height);

    public static bool Contains(PixelRectangle outer, PixelRectangle inner) =>
        inner.Left >= outer.Left && inner.Top >= outer.Top &&
        inner.Left + inner.Width <= outer.Left + outer.Width &&
        inner.Top + inner.Height <= outer.Top + outer.Height;
}
