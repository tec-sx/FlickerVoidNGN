using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;

namespace Straylight.Editor.Viewports;

/// <summary>A road or an area cut across: the flat part, its banks and the ground they meet, to scale with each other.</summary>
public sealed class SectionDiagram : Control
{
    public static readonly StyledProperty<double> FlatProperty = AvaloniaProperty.Register<SectionDiagram, double>(nameof(Flat), 5);
    public static readonly StyledProperty<double> BankProperty = AvaloniaProperty.Register<SectionDiagram, double>(nameof(Bank), 3);
    public static readonly StyledProperty<int> ModeProperty = AvaloniaProperty.Register<SectionDiagram, int>(nameof(Mode));
    public static readonly StyledProperty<bool> IsHoleProperty = AvaloniaProperty.Register<SectionDiagram, bool>(nameof(IsHole));
    public static readonly StyledProperty<string> CaptionProperty = AvaloniaProperty.Register<SectionDiagram, string>(nameof(Caption), string.Empty);

    private const double DrawingWidth = 258;
    private const double DrawingHeight = 112;
    private const int Points = 97;
    private const double Floor = 56;
    private const double Wave = 14;

    static SectionDiagram()
    {
        AffectsRender<SectionDiagram>(FlatProperty, BankProperty, ModeProperty, IsHoleProperty, CaptionProperty);
    }

    /// <summary>Metres across the flat part.</summary>
    public double Flat
    {
        get { return GetValue(FlatProperty); }
        set { SetValue(FlatProperty, value); }
    }

    /// <summary>Metres of each bank.</summary>
    public double Bank
    {
        get { return GetValue(BankProperty); }
        set { SetValue(BankProperty, value); }
    }

    /// <summary>0 sets the ground, 1 only raises it, 2 only lowers it.</summary>
    public int Mode
    {
        get { return GetValue(ModeProperty); }
        set { SetValue(ModeProperty, value); }
    }

    public bool IsHole
    {
        get { return GetValue(IsHoleProperty); }
        set { SetValue(IsHoleProperty, value); }
    }

    /// <summary>What the flat part measures, or is.</summary>
    public string Caption
    {
        get { return GetValue(CaptionProperty); }
        set { SetValue(CaptionProperty, value); }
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
        double across = Math.Max(Flat + (2 * Bank), 0.1);
        double metre = 190 / across;
        double middle = DrawingWidth / 2;
        double flat = Flat * metre / 2;
        double bank = Bank * metre;
        StreamGeometry ground = new StreamGeometry();
        StreamGeometry before = new StreamGeometry();
        StreamGeometry top = new StreamGeometry();
        using (StreamGeometryContext body = ground.Open())
        using (StreamGeometryContext old = before.Open())
        using (StreamGeometryContext line = top.Open())
        {
            body.BeginFigure(new Point(1, DrawingHeight - 24), true);
            for (int i = 0; i < Points; i++)
            {
                double x = 1 + ((DrawingWidth - 2) * i / (Points - 1));
                double was = Floor + (Wave * Math.Sin((x - 40) / 42));
                double laid = Lay(Math.Abs(x - middle), was, flat, bank);
                Point point = new Point(x, laid);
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

            body.LineTo(new Point(DrawingWidth - 1, DrawingHeight - 24));
            body.EndFigure(true);
            old.EndFigure(false);
            line.EndFigure(false);
        }

        context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(plane, 0.55)), null, ground);
        context.DrawGeometry(null, TimelineDrawing.Pen(guide, 1, true), before);
        context.DrawGeometry(null, TimelineDrawing.Pen(accent, 1.6), top);
        LandscapeDrawing.Measure(context, guide, text, middle - flat, middle + flat, DrawingHeight - 17, Caption);
        if (!IsHole && bank > 24)
        {
            LandscapeDrawing.Measure(context, guide, text, middle + flat, middle + flat + bank, DrawingHeight - 17, Bank.ToString("0.##") + " m");
        }
    }

    private double Lay(double away, double was, double flat, double bank)
    {
        if (IsHole)
        {
            if (away < flat)
            {
                return DrawingHeight - 24;
            }

            return was;
        }

        double wanted = Floor;
        if ((Mode == 1 && was < Floor) || (Mode == 2 && was > Floor))
        {
            wanted = was;
        }

        double share = 0;
        if (away > flat)
        {
            share = 1;
            if (bank > 0)
            {
                share = Math.Clamp((away - flat) / bank, 0, 1);
            }
        }

        share = share * share * (3 - (2 * share));
        return wanted + ((was - wanted) * share);
    }
}
