using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;

namespace Straylight.Editor.Viewports;

/// <summary>A house cut across at its outside wall: its floor over the ground, how far that is level beyond the wall and how it eases back, to scale with each other.</summary>
public sealed class SiteDiagram : Control
{
    public static readonly StyledProperty<bool> IsLevelProperty = AvaloniaProperty.Register<SiteDiagram, bool>(nameof(IsLevel));
    public static readonly StyledProperty<bool> HasCellarProperty = AvaloniaProperty.Register<SiteDiagram, bool>(nameof(HasCellar));
    public static readonly StyledProperty<double> MarginAcrossProperty = AvaloniaProperty.Register<SiteDiagram, double>(nameof(MarginAcross), 0.5);
    public static readonly StyledProperty<double> BankProperty = AvaloniaProperty.Register<SiteDiagram, double>(nameof(Bank), 2);
    public static readonly StyledProperty<double> StepProperty = AvaloniaProperty.Register<SiteDiagram, double>(nameof(Step), 0.2);

    private const double DrawingWidth = 258;
    private const double DrawingHeight = 128;
    private const double Foot = DrawingHeight - 24;
    private const double Floor = 56;
    private const double Inside = 56;
    private const int Points = 65;

    static SiteDiagram()
    {
        AffectsRender<SiteDiagram>(IsLevelProperty, HasCellarProperty, MarginAcrossProperty, BankProperty, StepProperty);
    }

    public bool IsLevel
    {
        get { return GetValue(IsLevelProperty); }
        set { SetValue(IsLevelProperty, value); }
    }

    public bool HasCellar
    {
        get { return GetValue(HasCellarProperty); }
        set { SetValue(HasCellarProperty, value); }
    }

    /// <summary>Metres of level ground beyond the wall.</summary>
    public double MarginAcross
    {
        get { return GetValue(MarginAcrossProperty); }
        set { SetValue(MarginAcrossProperty, value); }
    }

    /// <summary>Metres from the level ground to where it is as it was.</summary>
    public double Bank
    {
        get { return GetValue(BankProperty); }
        set { SetValue(BankProperty, value); }
    }

    /// <summary>Metres from the level ground up to the floor.</summary>
    public double Step
    {
        get { return GetValue(StepProperty); }
        set { SetValue(StepProperty, value); }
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
        Color light = ThemeColors.Find(this, "EditorDiagramLightBrush");
        double metre = Math.Min(150 / Math.Max(MarginAcross + Bank, 0.1), 60);
        double wall = Math.Clamp(0.3 * metre, 5, 16);
        double face = Inside + wall;
        double margin = MarginAcross * metre;
        double bank = Bank * metre;
        double pad = Floor + Math.Clamp(Step * metre, 3, 24);
        StreamGeometry ground = new StreamGeometry();
        StreamGeometry before = new StreamGeometry();
        StreamGeometry top = new StreamGeometry();
        using (StreamGeometryContext body = ground.Open())
        using (StreamGeometryContext old = before.Open())
        using (StreamGeometryContext line = top.Open())
        {
            double start = 1;
            if (HasCellar)
            {
                start = face;
            }

            body.BeginFigure(new Point(start, Foot), true);
            for (int i = 0; i < Points; i++)
            {
                double x = 1 + ((DrawingWidth - 2) * i / (Points - 1));
                double was = pad + 2 - (18 * Math.Sin((x - 78) / 62));
                double laid = was;
                if (IsLevel)
                {
                    double share = 0;
                    if (x > face + margin)
                    {
                        share = Math.Clamp((x - face - margin) / Math.Max(bank, 0.5), 0, 1);
                    }

                    share = share * share * (3 - (2 * share));
                    laid = pad + ((was - pad) * share);
                }

                if (x < face && !IsLevel)
                {
                    laid = Math.Max(laid, Floor + 6);
                }

                Point point = new Point(Math.Max(x, start), laid);
                body.LineTo(point);
                if (i == 0)
                {
                    old.BeginFigure(new Point(x, was), false);
                    line.BeginFigure(point, false);
                    continue;
                }

                old.LineTo(new Point(x, was));
                line.LineTo(point);
            }

            body.LineTo(new Point(DrawingWidth - 1, Foot));
            body.EndFigure(true);
            old.EndFigure(false);
            line.EndFigure(false);
        }

        context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(plane, 0.55)), null, ground);
        if (IsLevel)
        {
            context.DrawGeometry(null, TimelineDrawing.Pen(guide, 1, true), before);
        }

        context.DrawGeometry(null, TimelineDrawing.Pen(accent, 1.6), top);
        DrawHouse(context, plane, light, face, wall, pad);
        if (!IsLevel)
        {
            return;
        }

        if (margin > 26)
        {
            LandscapeDrawing.Measure(context, guide, text, face, face + margin, Foot + 7, Metres(MarginAcross));
        }

        if (bank > 26)
        {
            LandscapeDrawing.Measure(context, guide, text, face + margin, face + margin + bank, Foot + 7, Metres(Bank));
        }

        IPen thin = TimelineDrawing.Pen(guide, 1);
        double beside = face + 9;
        context.DrawLine(thin, new Point(face, Floor), new Point(beside + 4, Floor));
        context.DrawLine(thin, new Point(beside, Floor), new Point(beside, pad));
        LandscapeDrawing.Caption(context, Metres(Step), beside + 18, Floor - 8, text, 10);
    }

    // The wall, the floor it carries and, under a house with a cellar, the wall and the floor down there.
    private void DrawHouse(DrawingContext context, Color plane, Color light, double face, double wall, double pad)
    {
        IBrush solid = TimelineDrawing.Brush(plane);
        IPen edge = TimelineDrawing.Pen(light, 1);
        double foot = pad + 6;
        if (HasCellar)
        {
            foot = Foot - 1;
            context.DrawRectangle(solid, edge, new Rect(1, Foot - 7, Inside, 6));
        }

        context.DrawRectangle(solid, edge, new Rect(1, Floor, Inside, 6));
        context.DrawRectangle(solid, edge, new Rect(face - wall, 10, wall, foot - 10));
    }

    private static string Metres(double value)
    {
        return value.ToString("0.##") + " m";
    }
}
