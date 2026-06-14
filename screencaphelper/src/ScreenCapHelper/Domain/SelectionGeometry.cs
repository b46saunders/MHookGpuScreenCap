namespace ScreenCapHelper.Domain;

public static class SelectionGeometry
{
    public static SelectionPoint ClampToBounds(SelectionPoint point, PhysicalBounds bounds)
    {
        return new SelectionPoint(
            Math.Clamp(point.X, bounds.X, bounds.Right),
            Math.Clamp(point.Y, bounds.Y, bounds.Bottom));
    }

    public static bool TryCreateMonitorLocalSelection(
        SelectionPoint start,
        SelectionPoint end,
        PhysicalBounds monitorBounds,
        out SelectionResult result)
    {
        SelectionPoint clampedStart = ClampToBounds(start, monitorBounds);
        SelectionPoint clampedEnd = ClampToBounds(end, monitorBounds);

        int left = Math.Min(clampedStart.X, clampedEnd.X);
        int top = Math.Min(clampedStart.Y, clampedEnd.Y);
        int width = Math.Abs(clampedEnd.X - clampedStart.X);
        int height = Math.Abs(clampedEnd.Y - clampedStart.Y);

        if (width == 0 || height == 0)
        {
            result = default;
            return false;
        }

        result = new SelectionResult(
            left - monitorBounds.X,
            top - monitorBounds.Y,
            width,
            height);
        return true;
    }
}
