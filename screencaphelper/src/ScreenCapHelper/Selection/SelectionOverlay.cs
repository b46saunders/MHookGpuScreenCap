using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ScreenCapHelper.Domain;

namespace ScreenCapHelper.Selection;

internal sealed class SelectionOverlay : FrameworkElement
{
    private static readonly Brush DimBrush = new SolidColorBrush(Color.FromArgb(89, 0, 0, 0));
    private static readonly Brush BorderBrush = Brushes.Cyan;
    private static readonly Brush LabelBackgroundBrush = new SolidColorBrush(Color.FromArgb(220, 0, 0, 0));
    private static readonly Brush LabelForegroundBrush = Brushes.White;
    private readonly DpiTransform dpiTransform;
    private SelectionResult? selection;

    internal SelectionOverlay(DpiTransform dpiTransform)
    {
        this.dpiTransform = dpiTransform;
        SnapsToDevicePixels = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    internal void UpdateSelection(SelectionResult? value)
    {
        selection = value;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        Rect bounds = new(0, 0, ActualWidth, ActualHeight);
        if (selection is not SelectionResult value)
        {
            drawingContext.DrawRectangle(DimBrush, null, bounds);
            return;
        }

        Rect selected = Rect.Intersect(bounds, ToDipRect(value));
        if (selected.IsEmpty)
        {
            drawingContext.DrawRectangle(DimBrush, null, bounds);
            return;
        }

        DrawDimmedRegions(drawingContext, bounds, selected);
        DrawOutsideBorder(drawingContext, bounds, selected);
        DrawLabel(drawingContext, bounds, selected, value);
    }

    private Rect ToDipRect(SelectionResult value)
    {
        return new Rect(
            dpiTransform.PhysicalToDipX(value.X),
            dpiTransform.PhysicalToDipY(value.Y),
            dpiTransform.PhysicalToDipX(value.Width),
            dpiTransform.PhysicalToDipY(value.Height));
    }

    private static void DrawDimmedRegions(DrawingContext drawingContext, Rect bounds, Rect selected)
    {
        DrawRectangle(drawingContext, new Rect(0, 0, bounds.Width, Math.Max(0, selected.Top)), DimBrush);
        DrawRectangle(drawingContext, new Rect(0, selected.Bottom, bounds.Width, Math.Max(0, bounds.Height - selected.Bottom)), DimBrush);
        DrawRectangle(drawingContext, new Rect(0, selected.Top, Math.Max(0, selected.Left), selected.Height), DimBrush);
        DrawRectangle(drawingContext, new Rect(selected.Right, selected.Top, Math.Max(0, bounds.Width - selected.Right), selected.Height), DimBrush);
    }

    private void DrawOutsideBorder(DrawingContext drawingContext, Rect bounds, Rect selected)
    {
        double borderX = dpiTransform.PhysicalToDipX(2);
        double borderY = dpiTransform.PhysicalToDipY(2);

        DrawRectangle(
            drawingContext,
            new Rect(selected.Left, Math.Max(0, selected.Top - borderY), selected.Width, Math.Min(borderY, selected.Top)),
            BorderBrush);
        DrawRectangle(
            drawingContext,
            new Rect(selected.Left, selected.Bottom, selected.Width, Math.Min(borderY, bounds.Height - selected.Bottom)),
            BorderBrush);
        DrawRectangle(
            drawingContext,
            new Rect(Math.Max(0, selected.Left - borderX), selected.Top, Math.Min(borderX, selected.Left), selected.Height),
            BorderBrush);
        DrawRectangle(
            drawingContext,
            new Rect(selected.Right, selected.Top, Math.Min(borderX, bounds.Width - selected.Right), selected.Height),
            BorderBrush);
    }

    private void DrawLabel(DrawingContext drawingContext, Rect bounds, Rect selected, SelectionResult value)
    {
        string text = $"x:{value.X} y:{value.Y} h:{value.Height} w:{value.Width}";
        FormattedText formattedText = new(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            13,
            LabelForegroundBrush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

        const double paddingX = 7;
        const double paddingY = 4;
        const double gap = 6;
        double labelWidth = formattedText.Width + (paddingX * 2);
        double labelHeight = formattedText.Height + (paddingY * 2);
        double labelX = Math.Clamp(selected.Left, 0, Math.Max(0, bounds.Width - labelWidth));
        double labelY = selected.Top - gap - labelHeight;

        if (labelY < 0)
        {
            labelY = selected.Bottom + gap;
        }

        if (labelY + labelHeight > bounds.Height)
        {
            labelY = Math.Clamp(selected.Top + gap, 0, Math.Max(0, bounds.Height - labelHeight));
        }

        Rect labelBounds = new(labelX, labelY, labelWidth, labelHeight);
        drawingContext.DrawRoundedRectangle(LabelBackgroundBrush, null, labelBounds, 3, 3);
        drawingContext.DrawText(formattedText, new Point(labelX + paddingX, labelY + paddingY));
    }

    private static void DrawRectangle(DrawingContext drawingContext, Rect rectangle, Brush brush)
    {
        if (rectangle.Width > 0 && rectangle.Height > 0)
        {
            drawingContext.DrawRectangle(brush, null, rectangle);
        }
    }
}
