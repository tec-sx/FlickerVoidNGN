using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using BrushFalloff = Straylight.Engine.Services.Mathematics.Falloff;

namespace Straylight.Editor.Viewports;

/// <summary>A brush from the side: how much of its strength it works with from its middle to its rim, by the curve every brush has.</summary>
public sealed class BrushDiagram : Control
{
    public static readonly StyledProperty<double> RadiusProperty = AvaloniaProperty.Register<BrushDiagram, double>(nameof(Radius), 6);
    public static readonly StyledProperty<double> StrengthProperty = AvaloniaProperty.Register<BrushDiagram, double>(nameof(Strength), 50);
    public static readonly StyledProperty<double> FalloffProperty = AvaloniaProperty.Register<BrushDiagram, double>(nameof(Falloff), 60);

    private const double DrawingWidth = 258;
    private const double DrawingHeight = 104;
    private const int Points = 65;

    static BrushDiagram()
    {
        AffectsRender<BrushDiagram>(RadiusProperty, StrengthProperty, FalloffProperty);
    }

    public double Radius
    {
        get { return GetValue(RadiusProperty); }
        set { SetValue(RadiusProperty, value); }
    }

    /// <summary>In percent.</summary>
    public double Strength
    {
        get { return GetValue(StrengthProperty); }
        set { SetValue(StrengthProperty, value); }
    }

    /// <summary>In percent.</summary>
    public double Falloff
    {
        get { return GetValue(FalloffProperty); }
        set { SetValue(FalloffProperty, value); }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = Math.Min(DrawingWidth, availableSize.Width);
        return new Size(width, DrawingHeight * width / DrawingWidth);
    }

    public override void Render(DrawingContext context)
    {
        if (Bounds.Width <= 0)
        {
            return;
        }

        double scale = Bounds.Width / DrawingWidth;
        using DrawingContext.PushedState scaled = context.PushTransform(Matrix.CreateScale(scale, scale));
        LandscapeDrawing.Paper(context, this, DrawingWidth, DrawingHeight);
        Color accent = ThemeColors.Find(this, "EditorAccentBrush");
        Color plane = ThemeColors.Find(this, "EditorDiagramPlaneBrush");
        Color guide = ThemeColors.Find(this, "EditorGuideBrush");
        Color text = ThemeColors.Find(this, "EditorDiagramTextBrush");
        const double Left = 34;
        const double Right = 224;
        const double Floor = 74;
        const double Tallest = 48;
        double middle = (Left + Right) / 2;
        double half = (Right - Left) / 2;
        float falloff = (float)Falloff / 100;
        double rise = Tallest * Strength / 100;
        StreamGeometry hill = new StreamGeometry();
        StreamGeometry line = new StreamGeometry();
        using (StreamGeometryContext shape = hill.Open())
        using (StreamGeometryContext outline = line.Open())
        {
            shape.BeginFigure(new Point(Left, Floor), true);
            outline.BeginFigure(new Point(12, Floor), false);
            for (int i = 0; i < Points; i++)
            {
                double along = ((double)i / (Points - 1) * 2) - 1;
                float weight = BrushFalloff.GetWeight((float)Math.Abs(along), 1, falloff);
                Point point = new Point(middle + (along * half), Floor - (weight * rise));
                shape.LineTo(point);
                outline.LineTo(point);
            }

            shape.LineTo(new Point(Right, Floor));
            shape.EndFigure(true);
            outline.LineTo(new Point(DrawingWidth - 12, Floor));
            outline.EndFigure(false);
        }

        context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(plane, 0.55)), null, hill);
        IPen dotted = TimelineDrawing.Pen(guide, 1, true);
        double hard = half * (1 - falloff);
        if (falloff > 0.02f && falloff < 0.98f)
        {
            context.DrawLine(dotted, new Point(middle - hard, Floor - rise - 6), new Point(middle - hard, Floor));
            context.DrawLine(dotted, new Point(middle + hard, Floor - rise - 6), new Point(middle + hard, Floor));
        }

        context.DrawGeometry(null, TimelineDrawing.Pen(accent, 1.6), line);
        LandscapeDrawing.Measure(context, guide, text, middle, Right, 88, Radius.ToString("0.##") + " m");
        LandscapeDrawing.Caption(context, Strength.ToString("0") + " %", middle, Floor - rise - 13, accent, 11);
    }
}
