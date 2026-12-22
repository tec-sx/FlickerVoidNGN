using System;
using Noesis;

namespace Straylight.Kits.Interface.Controls;

/// <summary>
/// A HUD panel's frame: a see-through fill inside a thin outline with two cut corners and short ticks at the others, drawn in one
/// stroke brush, white by default so the theme's tint colours every frame at once. The ticks stand just outside the outline, in a band
/// it keeps inside its bounds; the padding is measured from the outline.
/// </summary>
public sealed class HudFrame : Decorator
{
    /// <summary>How far the ticks reach past the outline: their gap and half their width.</summary>
    public const float TickReach = TickGap + 1;

    private const float TickGap = 2;

    private Brush? _stroke;
    private Pen? _edge;
    private Pen? _tick;

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke),
        typeof(Brush),
        typeof(HudFrame),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill),
        typeof(Brush),
        typeof(HudFrame),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ChamferProperty = DependencyProperty.Register(
        nameof(Chamfer),
        typeof(float),
        typeof(HudFrame),
        new FrameworkPropertyMetadata(10f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register(
        nameof(Padding),
        typeof(Thickness),
        typeof(HudFrame),
        new FrameworkPropertyMetadata(new Thickness(16, 12, 16, 12), FrameworkPropertyMetadataOptions.AffectsMeasure));

    public Brush? Stroke
    {
        get
        {
            return (Brush?)GetValue(StrokeProperty);
        }
        set
        {
            SetValue(StrokeProperty, value);
        }
    }

    public Brush? Fill
    {
        get
        {
            return (Brush?)GetValue(FillProperty);
        }
        set
        {
            SetValue(FillProperty, value);
        }
    }

    /// <summary>How far the cut corners (top left and bottom right) reach along each side.</summary>
    public float Chamfer
    {
        get
        {
            return (float)GetValue(ChamferProperty);
        }
        set
        {
            SetValue(ChamferProperty, value);
        }
    }

    public Thickness Padding
    {
        get
        {
            return (Thickness)GetValue(PaddingProperty);
        }
        set
        {
            SetValue(PaddingProperty, value);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Thickness padding = Padding;
        float across = (2 * TickReach) + padding.Left + padding.Right;
        float down = (2 * TickReach) + padding.Top + padding.Bottom;
        UIElement? child = Child;
        if (child is null)
        {
            return new Size(across, down);
        }

        float width = Math.Max(availableSize.Width - across, 0);
        float height = Math.Max(availableSize.Height - down, 0);
        child.Measure(new Size(width, height));
        Size measured = child.DesiredSize;
        return new Size(measured.Width + across, measured.Height + down);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Thickness padding = Padding;
        float left = TickReach + padding.Left;
        float top = TickReach + padding.Top;
        float width = Math.Max(finalSize.Width - left - TickReach - padding.Right, 0);
        float height = Math.Max(finalSize.Height - top - TickReach - padding.Bottom, 0);
        UIElement? child = Child;
        if (child is not null)
        {
            child.Arrange(new Rect(left, top, width, height));
        }

        return finalSize;
    }

    protected override void OnRender(DrawingContext context)
    {
        float outlineWidth = ActualWidth - (2 * TickReach);
        float outlineHeight = ActualHeight - (2 * TickReach);
        float cut = Math.Min(Chamfer, Math.Min(outlineWidth, outlineHeight) / 2);
        float left = TickReach + 0.5f;
        float top = TickReach + 0.5f;
        float right = TickReach + outlineWidth - 0.5f;
        float bottom = TickReach + outlineHeight - 0.5f;
        StreamGeometry outline = new StreamGeometry();
        using (StreamGeometryContext path = outline.Open())
        {
            path.BeginFigure(new Point(left + cut, top), isFilled: true, isClosed: true);
            path.LineTo(new Point(right, top), isStroked: true, isSmoothJoin: false);
            path.LineTo(new Point(right, bottom - cut), isStroked: true, isSmoothJoin: false);
            path.LineTo(new Point(right - cut, bottom), isStroked: true, isSmoothJoin: false);
            path.LineTo(new Point(left, bottom), isStroked: true, isSmoothJoin: false);
            path.LineTo(new Point(left, top + cut), isStroked: true, isSmoothJoin: false);
        }

        MakePens();
        context.DrawGeometry(Fill, _edge, outline);

        // Ticks just outside the two square corners, a little heavier than the outline.
        context.DrawLine(_tick, new Point(right - cut, top - TickGap), new Point(right + TickGap, top - TickGap));
        context.DrawLine(_tick, new Point(right + TickGap, top - TickGap), new Point(right + TickGap, top + cut));
        context.DrawLine(_tick, new Point(left - TickGap, bottom - cut), new Point(left - TickGap, bottom + TickGap));
        context.DrawLine(_tick, new Point(left - TickGap, bottom + TickGap), new Point(left + cut, bottom + TickGap));
    }

    private void MakePens()
    {
        Brush? stroke = Stroke;
        if (_edge is not null && ReferenceEquals(stroke, _stroke))
        {
            return;
        }

        _stroke = stroke;
        _edge = MakePen(stroke, 1);
        _tick = MakePen(stroke, 2);
    }

    private static Pen MakePen(Brush? stroke, float thickness)
    {
        Pen pen = new Pen();
        pen.Brush = stroke;
        pen.Thickness = thickness;
        pen.StartLineCap = PenLineCap.Square;
        pen.EndLineCap = PenLineCap.Square;
        return pen;
    }
}
