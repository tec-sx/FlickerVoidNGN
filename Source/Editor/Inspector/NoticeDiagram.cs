using System;
using System.Globalization;

using Avalonia;
using Avalonia.Data;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Senses.Awareness;

namespace Straylight.Editor.Inspector;

/// <summary>
/// How sure somebody grows and how it calms, over time: up while it looks at one in full light right before it, level once that one is
/// gone, then down, with the levels it turns curious and suspicious at. Short times are drawn wider than they are, so all show;
/// its handles drag each time.
/// </summary>
public sealed class NoticeDiagram : HandleDiagram
{
    public static readonly StyledProperty<double> NoticeSecondsProperty =
        AvaloniaProperty.Register<NoticeDiagram, double>(nameof(NoticeSeconds), 1.5, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> HoldSecondsProperty =
        AvaloniaProperty.Register<NoticeDiagram, double>(nameof(HoldSeconds), 2, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> CalmSecondsProperty =
        AvaloniaProperty.Register<NoticeDiagram, double>(nameof(CalmSeconds), 20, defaultBindingMode: BindingMode.TwoWay);

    private const double DrawingHeight = 104;
    private const double Left = 14;
    private const double Top = 18;
    private const double Foot = 26;
    private const double RightEdge = 14;

    // The room a time of nothing still takes, so its handle can be taken.
    private const double Least = 0.35;

    private double _taken;
    private double _takenX;
    private double _perPixel;

    static NoticeDiagram()
    {
        AffectsRender<NoticeDiagram>(NoticeSecondsProperty, HoldSecondsProperty, CalmSecondsProperty);
    }

    /// <summary>Seconds until it is sure.</summary>
    public double NoticeSeconds
    {
        get { return GetValue(NoticeSecondsProperty); }
        set { SetValue(NoticeSecondsProperty, value); }
    }

    public double HoldSeconds
    {
        get { return GetValue(HoldSecondsProperty); }
        set { SetValue(HoldSecondsProperty, value); }
    }

    /// <summary>Seconds from sure to calm; 0 never calms.</summary>
    public double CalmSeconds
    {
        get { return GetValue(CalmSecondsProperty); }
        set { SetValue(CalmSecondsProperty, value); }
    }

    protected override int HandleCount
    {
        get { return CalmSeconds > 0 ? 3 : 2; }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 260 : availableSize.Width;
        return new Size(width, DrawingHeight);
    }

    protected override Point GetHandle(int index)
    {
        double y = Top;
        if (index == 2)
        {
            y = Bounds.Height - Foot;
        }

        return new Point(GetEnd(index), y);
    }

    protected override void Take(int index)
    {
        _taken = GetSeconds(index);
        _takenX = GetEnd(index);
        double from = index == 0 ? Left : GetEnd(index - 1);
        _perPixel = Math.Max(_taken, 0.25) / Math.Max(_takenX - from, 8);
    }

    protected override void DragTo(int index, Point point)
    {
        double seconds = _taken + ((point.X - _takenX) * _perPixel);
        seconds = Math.Round(seconds, seconds < 10 ? 1 : 0);
        if (index == 0)
        {
            SetCurrentValue(NoticeSecondsProperty, Math.Clamp(seconds, 0.1, 60));
        }
        else if (index == 1)
        {
            SetCurrentValue(HoldSecondsProperty, Math.Clamp(seconds, 0, 600));
        }
        else
        {
            SetCurrentValue(CalmSecondsProperty, Math.Clamp(seconds, 0.5, 3600));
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
        Color guide = ThemeColors.Find(this, "EditorGuideBrush");
        Color text = ThemeColors.Find(this, "EditorDiagramTextBrush");
        Color paper = ThemeColors.Find(this, "EditorDiagramBrush");
        double floor = Bounds.Height - Foot;
        double right = Bounds.Width - RightEdge;
        DrawLevel(context, guide, text, "suspicious", AwarenessTable.SuspiciousLevel, floor, right);
        DrawLevel(context, guide, text, "curious", AwarenessTable.CuriousLevel, floor, right);
        StreamGeometry under = new StreamGeometry();
        StreamGeometry line = new StreamGeometry();
        using (StreamGeometryContext shape = under.Open())
        using (StreamGeometryContext outline = line.Open())
        {
            shape.BeginFigure(new Point(Left, floor), true);
            outline.BeginFigure(new Point(Left, floor), false);
            for (int i = 0; i < 2; i++)
            {
                shape.LineTo(new Point(GetEnd(i), Top));
                outline.LineTo(new Point(GetEnd(i), Top));
            }

            Point last = new Point(GetEnd(2), CalmSeconds > 0 ? floor : Top);
            shape.LineTo(last);
            outline.LineTo(last);
            shape.LineTo(new Point(GetEnd(2), floor));
            shape.EndFigure(true);
            outline.EndFigure(false);
        }

        context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(accent, 0.14)), null, under);
        context.DrawGeometry(null, TimelineDrawing.Pen(accent, 1.6), line);
        DrawHandles(context, accent, paper);
        DrawSpan(context, guide, text, Left, GetEnd(0), "sure " + Seconds(NoticeSeconds));
        DrawSpan(context, guide, text, GetEnd(0), GetEnd(1), "holds " + Seconds(HoldSeconds));
        string calms = CalmSeconds > 0 ? "calms " + Seconds(CalmSeconds) : "never calms";
        DrawSpan(context, guide, text, GetEnd(1), GetEnd(2), calms);
    }

    private void DrawLevel(DrawingContext context, Color line, Color text, string name, double level, double floor, double right)
    {
        double y = floor - ((floor - Top) * level);
        context.DrawLine(TimelineDrawing.Pen(line, 1, true), new Point(Left, y), new Point(right, y));
        FormattedText words = TimelineDrawing.Text(name, 9.5, text);
        context.DrawText(words, new Point(right - words.Width, y - words.Height - 1));
    }

    // What a stretch of the line lasts, under it; left out where it has no room.
    private void DrawSpan(DrawingContext context, Color line, Color text, double from, double to, string words)
    {
        double y = Bounds.Height - Foot + 6;
        IPen pen = TimelineDrawing.Pen(line, 1);
        context.DrawLine(pen, new Point(from + 2, y), new Point(to - 2, y));
        FormattedText shown = TimelineDrawing.Text(words, 10, text);
        if (shown.Width > to - from)
        {
            shown = TimelineDrawing.Text(words.Substring(words.IndexOf(' ') + 1), 10, text);
        }

        if (shown.Width <= to - from + 6)
        {
            context.DrawText(shown, new Point(((from + to) / 2) - (shown.Width / 2), y + 3));
        }
    }

    // Where a stretch ends: each as wide as the root of its time.
    private double GetEnd(int index)
    {
        double all = 0;
        double until = 0;
        for (int i = 0; i < 3; i++)
        {
            double seconds = GetSeconds(i);
            if (i == 2 && seconds <= 0)
            {
                seconds = 20;
            }

            double wide = Math.Max(Math.Sqrt(seconds), Least);
            all += wide;
            if (i <= index)
            {
                until += wide;
            }
        }

        return Left + ((Bounds.Width - Left - RightEdge) * until / all);
    }

    private double GetSeconds(int index)
    {
        switch (index)
        {
            case 0:
                return NoticeSeconds;
            case 1:
                return HoldSeconds;
            default:
                return CalmSeconds;
        }
    }

    private static string Seconds(double value)
    {
        return value.ToString("0.#", CultureInfo.InvariantCulture) + " s";
    }
}
