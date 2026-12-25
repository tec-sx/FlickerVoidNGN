using System;
using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using Straylight.Extensions.Water;
using Straylight.Extensions.Water.Looks;

namespace Straylight.Editor.Viewports;

/// <summary>Water cut across: its bed and banks, the surface over them in the look's own colours, how wide and how deep it is.</summary>
public sealed class WaterSection : Control
{
    public static readonly StyledProperty<int> ShapeProperty = AvaloniaProperty.Register<WaterSection, int>(nameof(Shape));
    public static readonly StyledProperty<double> AcrossProperty = AvaloniaProperty.Register<WaterSection, double>(nameof(Across), 5);
    public static readonly StyledProperty<double> DepthProperty = AvaloniaProperty.Register<WaterSection, double>(nameof(Depth), 1);
    public static readonly StyledProperty<double> BankProperty = AvaloniaProperty.Register<WaterSection, double>(nameof(Bank), 1.5);
    public static readonly StyledProperty<double> SpeedProperty = AvaloniaProperty.Register<WaterSection, double>(nameof(Speed));
    public static readonly StyledProperty<bool> CarvesProperty = AvaloniaProperty.Register<WaterSection, bool>(nameof(Carves), true);
    public static readonly StyledProperty<WaterLook?> LookProperty = AvaloniaProperty.Register<WaterSection, WaterLook?>(nameof(Look));

    private const double DrawingWidth = 258;
    private const double DrawingHeight = 112;
    private const double Level = 34;
    private const double Foot = DrawingHeight - 24;
    private const double Banked = 6;
    private const int Points = 121;

    // The share of a river's width that is as deep as its point says; from there its bed climbs to the banks.
    private const double FlatShare = 0.55;

    static WaterSection()
    {
        AffectsRender<WaterSection>(ShapeProperty, AcrossProperty, DepthProperty, BankProperty, SpeedProperty, CarvesProperty, LookProperty);
    }

    /// <summary>A river, a lake or the sea, by <see cref="WaterShapeType"/>'s number.</summary>
    public int Shape
    {
        get { return GetValue(ShapeProperty); }
        set { SetValue(ShapeProperty, value); }
    }

    /// <summary>Metres of water from bank to bank.</summary>
    public double Across
    {
        get { return GetValue(AcrossProperty); }
        set { SetValue(AcrossProperty, value); }
    }

    public double Depth
    {
        get { return GetValue(DepthProperty); }
        set { SetValue(DepthProperty, value); }
    }

    public double Bank
    {
        get { return GetValue(BankProperty); }
        set { SetValue(BankProperty, value); }
    }

    /// <summary>Metres a second a river runs.</summary>
    public double Speed
    {
        get { return GetValue(SpeedProperty); }
        set { SetValue(SpeedProperty, value); }
    }

    /// <summary>Whether the bed is cut into the ground, or the ground's own.</summary>
    public bool Carves
    {
        get { return GetValue(CarvesProperty); }
        set { SetValue(CarvesProperty, value); }
    }

    public WaterLook? Look
    {
        get { return GetValue(LookProperty); }
        set { SetValue(LookProperty, value); }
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
        bool isSea = Shape == (int)WaterShapeType.Sea;
        double across = Math.Max(Across, 0.5);
        double bank = 0;
        if (Carves)
        {
            bank = Bank;
        }

        double metre = 196 / (across + (2 * bank));
        double middle = DrawingWidth / 2;
        double half = across * metre / 2;
        double deep = Math.Clamp(Depth * metre, 10, Foot - Level - 6);
        StreamGeometry ground = new StreamGeometry();
        StreamGeometry bed = new StreamGeometry();
        StreamGeometry water = new StreamGeometry();
        using (StreamGeometryContext body = ground.Open())
        using (StreamGeometryContext line = bed.Open())
        using (StreamGeometryContext wet = water.Open())
        {
            body.BeginFigure(new Point(1, Foot), true);
            wet.BeginFigure(new Point(1, Level), true);
            for (int i = 0; i < Points; i++)
            {
                double x = 1 + ((DrawingWidth - 2) * i / (Points - 1));
                double y = FindBeach(x);
                if (!isSea)
                {
                    y = FindBed(Math.Abs(x - middle), half, bank * metre, deep);
                }

                Point point = new Point(x, y);
                body.LineTo(point);
                wet.LineTo(new Point(x, Math.Max(y, Level)));
                if (i == 0)
                {
                    line.BeginFigure(point, false);
                }
                else
                {
                    line.LineTo(point);
                }
            }

            body.LineTo(new Point(DrawingWidth - 1, Foot));
            body.EndFigure(true);
            wet.LineTo(new Point(DrawingWidth - 1, Level));
            wet.EndFigure(true);
            line.EndFigure(false);
        }

        context.DrawGeometry(MakeWater(), null, water);
        context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(plane, 0.55)), null, ground);
        context.DrawGeometry(null, TimelineDrawing.Pen(accent, 1.6), bed);
        if (isSea)
        {
            return;
        }

        Color surface = ToColor(new Vector3(0.62f, 0.74f, 0.78f));
        context.DrawLine(TimelineDrawing.Pen(surface, 1.2), new Point(middle - half, Level), new Point(middle + half, Level));
        LandscapeDrawing.Measure(context, guide, text, middle - half, middle + half, DrawingHeight - 17, Across.ToString("0.##") + " m");
        IPen dotted = TimelineDrawing.Pen(guide, 1, true);
        context.DrawLine(dotted, new Point(middle, Level), new Point(middle, Level + deep));
        LandscapeDrawing.Caption(context, Depth.ToString("0.##") + " m", middle + 22, Level + (deep / 2) + 1, text, 10);
        if (Shape == (int)WaterShapeType.River)
        {
            DrawSpeed(context, accent, middle);
        }
    }

    // An arrow over the water, as long as the river is fast.
    private void DrawSpeed(DrawingContext context, Color accent, double middle)
    {
        double length = 12 + (Math.Min(Speed, 12) * 7);
        double left = middle - (length / 2);
        double right = middle + (length / 2);
        IPen pen = TimelineDrawing.Pen(accent, 1.4);
        const double Y = Level - 12;
        context.DrawLine(pen, new Point(left, Y), new Point(right, Y));
        context.DrawLine(pen, new Point(right - 4, Y - 3.5), new Point(right, Y));
        context.DrawLine(pen, new Point(right - 4, Y + 3.5), new Point(right, Y));
        LandscapeDrawing.Caption(context, Speed.ToString("0.##") + " m/s", middle, Y - 9, accent, 10);
    }

    private IBrush MakeWater()
    {
        LinearGradientBrush brush = new LinearGradientBrush();
        brush.StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative);
        brush.EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative);
        for (int i = 0; i <= 4; i++)
        {
            float share = i / 4f;
            Vector3 color = FindWater((float)Depth * share);
            brush.GradientStops.Add(new GradientStop(ToColor(color), share));
        }

        return brush;
    }

    // What the light is after so many metres down and up again.
    private Vector3 FindWater(float depth)
    {
        if (Look is null)
        {
            return new Vector3(0.1f, 0.2f, 0.22f);
        }

        Vector3 lost = (Look.Values.Absorption + new Vector3(Look.Values.Murk)) * (depth * 2);
        Vector3 kept = new Vector3(MathF.Exp(-lost.X), MathF.Exp(-lost.Y), MathF.Exp(-lost.Z));
        float hidden = 1 - MathF.Exp(-(Look.Values.Murk + 0.12f) * depth * 2);
        return (new Vector3(0.24f, 0.33f, 0.33f) * kept) + (Look.Values.Scatter * (2.6f * hidden));
    }

    private double FindBed(double away, double half, double bank, double deep)
    {
        double top = Level - Banked;
        if (Shape == (int)WaterShapeType.Lake && !Carves)
        {
            // The ground's own hollow, past the shore as well.
            double share = Math.Min(away / half, 1.45);
            double bowl = share * share * (1.5 - (0.5 * share * share));
            return Math.Max(Level + (deep * (1 - bowl)), top - 8);
        }

        double flat = half * FlatShare;
        if (away <= flat)
        {
            return Level + deep;
        }

        if (away <= half)
        {
            double share = (away - flat) / (half - flat);
            return Level + (deep * (1 - (share * share * (3 - (2 * share)))));
        }

        double past = Math.Clamp((away - half) / Math.Max(bank, 4), 0, 1);
        return Level - (Banked * past * (2 - past));
    }

    private static double FindBeach(double x)
    {
        double share = Math.Clamp((x - 20) / (DrawingWidth - 60), 0, 1);
        double fall = share * share * (3 - (2 * share));
        return Level - 12 + (fall * (Foot - Level + 4)) + (1.6 * Math.Sin(x / 15));
    }

    private static Color ToColor(Vector3 linear)
    {
        Vector3 shown = Straylight.Editor.Core.Inspector.ColorFieldViewModel.ToSrgb(Vector3.Clamp(linear, Vector3.Zero, Vector3.One));
        return Color.FromRgb((byte)(shown.X * 255), (byte)(shown.Y * 255), (byte)(shown.Z * 255));
    }
}
