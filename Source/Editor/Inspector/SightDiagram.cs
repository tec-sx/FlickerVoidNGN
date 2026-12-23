using System;
using System.Globalization;

using Avalonia;
using Avalonia.Data;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Inspector;

/// <summary>
/// Somebody's sight and hearing seen from above, facing up: the cone of sight with its best part washed, the ring it notices all
/// within and the dashed one it hears in, to one scale. Its handles drag how far it sees, how wide, and how far it hears.
/// </summary>
public sealed class SightDiagram : HandleDiagram
{
    public static readonly StyledProperty<double> SightRangeProperty =
        AvaloniaProperty.Register<SightDiagram, double>(nameof(SightRange), 10, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> SightAngleProperty =
        AvaloniaProperty.Register<SightDiagram, double>(nameof(SightAngle), 120, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> HearingRangeProperty =
        AvaloniaProperty.Register<SightDiagram, double>(nameof(HearingRange), 15, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> NearRangeProperty = AvaloniaProperty.Register<SightDiagram, double>(nameof(NearRange));
    public static readonly StyledProperty<double> FocusAngleProperty = AvaloniaProperty.Register<SightDiagram, double>(nameof(FocusAngle));

    private const double DrawingHeight = 152;
    private const double Edge = 16;
    private const double MostRange = 200;

    private double _takenScale;

    static SightDiagram()
    {
        AffectsRender<SightDiagram>(SightRangeProperty, SightAngleProperty, HearingRangeProperty, NearRangeProperty, FocusAngleProperty);
    }

    public double SightRange
    {
        get { return GetValue(SightRangeProperty); }
        set { SetValue(SightRangeProperty, value); }
    }

    /// <summary>The whole width of the view, in degrees.</summary>
    public double SightAngle
    {
        get { return GetValue(SightAngleProperty); }
        set { SetValue(SightAngleProperty, value); }
    }

    public double HearingRange
    {
        get { return GetValue(HearingRangeProperty); }
        set { SetValue(HearingRangeProperty, value); }
    }

    public double NearRange
    {
        get { return GetValue(NearRangeProperty); }
        set { SetValue(NearRangeProperty, value); }
    }

    /// <summary>The width of the part it sees best in; 0 draws none.</summary>
    public double FocusAngle
    {
        get { return GetValue(FocusAngleProperty); }
        set { SetValue(FocusAngleProperty, value); }
    }

    protected override int HandleCount
    {
        get { return 3; }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 260 : availableSize.Width;
        return new Size(width, DrawingHeight);
    }

    protected override Point GetHandle(int index)
    {
        double scale = GetScale();
        switch (index)
        {
            case 0:
                return At(SightRange * scale, 0);
            case 1:
                return At(SightRange * scale, SightAngle / 2);
            default:
                return At(HearingRange * scale, 180);
        }
    }

    // The scale stands still while a handle is in hand, or the drawing would run from the mouse.
    protected override void Take(int index)
    {
        _takenScale = GetScale();
    }

    protected override void DragTo(int index, Point point)
    {
        double scale = Math.Max(_takenScale, 1e-3);
        double acrossX = point.X - Middle.X;
        double acrossY = Middle.Y - point.Y;
        double away = Math.Sqrt((acrossX * acrossX) + (acrossY * acrossY)) / scale;
        if (index == 1)
        {
            double angle = Math.Abs(Math.Atan2(acrossX, acrossY)) * 360 / Math.PI;
            SetCurrentValue(SightAngleProperty, Math.Clamp(Math.Round(angle), 1, 360));
            return;
        }

        double range = Math.Clamp(Math.Round(away, 1), 0, MostRange);
        if (index == 0)
        {
            SetCurrentValue(SightRangeProperty, range);
        }
        else
        {
            SetCurrentValue(HearingRangeProperty, range);
        }
    }

    public override void Render(DrawingContext context)
    {
        if (Bounds.Width <= 0)
        {
            return;
        }

        LandscapeDrawing.Paper(context, this, Bounds.Width, Bounds.Height);
        Color accent = ThemeColors.Find(this, "EditorAccentBrush");
        Color plane = ThemeColors.Find(this, "EditorDiagramPlaneBrush");
        Color guide = ThemeColors.Find(this, "EditorGuideBrush");
        Color text = ThemeColors.Find(this, "EditorDiagramTextBrush");
        Color paper = ThemeColors.Find(this, "EditorDiagramBrush");
        double scale = GetScale();
        using DrawingContext.PushedState clipped = context.PushClip(new Rect(1, 1, Bounds.Width - 2, Bounds.Height - 2));
        double hearing = HearingRange * scale;
        if (hearing > 1)
        {
            context.DrawEllipse(null, TimelineDrawing.Pen(guide, 1.2, true), Middle, hearing, hearing);
        }

        double sight = SightRange * scale;
        IPen line = TimelineDrawing.Pen(accent, 1.6);
        context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(plane, 0.35)), line, Wedge(sight, SightAngle));
        if (FocusAngle > 0)
        {
            double focus = Math.Min(FocusAngle, SightAngle);
            context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(accent, 0.2)), null, Wedge(sight, focus));
        }

        double near = NearRange * scale;
        if (near > 1)
        {
            context.DrawEllipse(null, TimelineDrawing.Pen(ThemeColors.Fade(accent, 0.75), 1), Middle, near, near);
        }

        context.DrawEllipse(TimelineDrawing.Brush(text), null, Middle, 3, 3);
        DrawHandles(context, accent, paper);
        Point top = GetHandle(0);
        double under = top.Y < 24 ? 13 : -12;
        LandscapeDrawing.Caption(context, Metres(SightRange), top.X, top.Y + under, accent, 11);
        if (hearing > 1)
        {
            FormattedText hears = TimelineDrawing.Text("hears " + Metres(HearingRange), 10, text);
            context.DrawText(hears, new Point(Bounds.Width - hears.Width - 8, Bounds.Height - hears.Height - 6));
        }

        DrawScale(context, guide, text, scale);
    }

    private Point Middle
    {
        get
        {
            double scale = GetScale();
            double under = Math.Max(HearingRange, SightAngle > 180 ? SightRange : 0) * scale;
            return new Point(Bounds.Width / 2, Bounds.Height - Edge - under);
        }
    }

    private double GetScale()
    {
        if (IsDragging)
        {
            return _takenScale;
        }

        double over = Math.Max(Math.Max(SightRange, HearingRange), 1);
        double under = Math.Max(HearingRange, SightAngle > 180 ? SightRange : 0);
        double tall = (Bounds.Height - (2 * Edge)) / (over + under);
        double wide = (Bounds.Width - (2 * Edge)) / (2 * over);
        return Math.Min(tall, wide);
    }

    private Point At(double away, double degrees)
    {
        double angle = degrees * Math.PI / 180;
        Point middle = Middle;
        return new Point(middle.X + (Math.Sin(angle) * away), middle.Y - (Math.Cos(angle) * away));
    }

    private StreamGeometry Wedge(double away, double degrees)
    {
        StreamGeometry wedge = new StreamGeometry();
        using StreamGeometryContext shape = wedge.Open();
        int segments = Math.Max((int)(degrees / 4), 2);
        bool isWhole = degrees >= 360;
        Point first = Middle;
        int start = 0;
        if (isWhole)
        {
            first = At(away, -180);
            start = 1;
        }

        shape.BeginFigure(first, true);
        for (int i = start; i <= segments; i++)
        {
            shape.LineTo(At(away, (degrees * i / segments) - (degrees / 2)));
        }

        shape.EndFigure(true);
        return wedge;
    }

    // A length in whole metres, as near to a sixth of the drawing as one of 1, 2, 5 and their tens comes.
    private void DrawScale(DrawingContext context, Color line, Color text, double scale)
    {
        double wanted = Bounds.Width / 6 / scale;
        double tens = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(wanted, 1))));
        double metres = tens;
        if (wanted >= tens * 5)
        {
            metres = tens * 5;
        }
        else if (wanted >= tens * 2)
        {
            metres = tens * 2;
        }

        double y = Bounds.Height - 9;
        double right = 9 + (metres * scale);
        IPen pen = TimelineDrawing.Pen(line, 1);
        context.DrawLine(pen, new Point(9, y), new Point(right, y));
        context.DrawLine(pen, new Point(9, y - 3), new Point(9, y + 3));
        context.DrawLine(pen, new Point(right, y - 3), new Point(right, y + 3));
        FormattedText words = TimelineDrawing.Text(Metres(metres), 10, text);
        context.DrawText(words, new Point(9, y - 5 - words.Height));
    }

    private static string Metres(double value)
    {
        return value.ToString("0.#", CultureInfo.InvariantCulture) + " m";
    }
}
