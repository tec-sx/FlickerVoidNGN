using System.Globalization;

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

using Straylight.Editor.Core.Timelines;

namespace Straylight.Editor.Controls.Timelines;

/// <summary>What the timeline controls draw alike: text, crisp lines, diamonds, the position chip and the shade outside a day.</summary>
public static class TimelineDrawing
{
    public const double ChipWidth = 44;

    public const double ChipHeight = 15;

    public const double ChipRadius = 3;

    private static readonly Typeface Regular = new(FontFamily.Default);
    private static readonly Typeface Medium = new(FontFamily.Default, FontStyle.Normal, FontWeight.Medium);
    private static readonly Typeface SemiBold = new(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Typeface Bold = new(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);

    /// <summary>How many brushes or pens are kept before they are all dropped and made again as needed.</summary>
    private const int MaxKept = 512;

    // Timelines redraw many times a second with a handful of colours, so their brushes and pens are made once and kept (UI thread only).
    // Laid-out text is not: it holds the platform's font resources, so the controls keep their own.
    private static readonly Dictionary<Color, IImmutableSolidColorBrush> Brushes = [];
    private static readonly Dictionary<(Color Color, double Width, bool Dashed), IPen> Pens = [];
    private static readonly ImmutableDashStyle Dash = new(DashStyle.Dash.Dashes!, DashStyle.Dash.Offset);

    /// <summary>A kept brush of the colour.</summary>
    public static IImmutableSolidColorBrush Brush(Color color)
    {
        if (Brushes.TryGetValue(color, out IImmutableSolidColorBrush? kept))
        {
            return kept;
        }

        Forget(Brushes);
        ImmutableSolidColorBrush brush = new(color);
        Brushes.Add(color, brush);
        return brush;
    }

    /// <summary>A kept pen of the colour and width, solid or dashed.</summary>
    public static IPen Pen(Color color, double width, bool dashed = false)
    {
        if (Pens.TryGetValue((color, width, dashed), out IPen? kept))
        {
            return kept;
        }

        Forget(Pens);
        IImmutableSolidColorBrush brush = Brush(color);
        ImmutableDashStyle? dash = null;
        if (dashed)
        {
            dash = Dash;
        }

        ImmutablePen pen = new(brush, width, dash);
        Pens.Add((color, width, dashed), pen);
        return pen;
    }

    public static FormattedText Text(string text, double size, Color color, FontWeight weight = FontWeight.Normal)
    {
        Typeface typeface = weight switch
        {
            FontWeight.Medium => Medium,
            FontWeight.SemiBold => SemiBold,
            FontWeight.Bold => Bold,
            _ => Regular,
        };
        IImmutableSolidColorBrush brush = Brush(color);
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, brush);
    }

    public static double Crisp(double position) => Math.Floor(position) + 0.5;

    public static void VerticalLine(DrawingContext context, Color color, double x, double top, double bottom)
    {
        IPen pen = Pen(color, 1);
        double crisp = Crisp(x);
        context.DrawLine(pen, new Point(crisp, top), new Point(crisp, bottom));
    }

    public static void HorizontalLine(DrawingContext context, Color color, double y, double left, double right)
    {
        IPen pen = Pen(color, 1);
        double crisp = Crisp(y);
        context.DrawLine(pen, new Point(left, crisp), new Point(right, crisp));
    }

    /// <summary>A square turned 45 degrees with slightly rounded corners, as the markers and keys of the designs.</summary>
    public static Geometry Diamond(Point centre, double side)
    {
        double half = side * Math.Sqrt(2) / 2;
        StreamGeometry geometry = new();
        using StreamGeometryContext figure = geometry.Open();
        figure.BeginFigure(new Point(centre.X, centre.Y - half), true);
        figure.LineTo(new Point(centre.X + half, centre.Y));
        figure.LineTo(new Point(centre.X, centre.Y + half));
        figure.LineTo(new Point(centre.X - half, centre.Y));
        figure.EndFigure(true);
        return geometry;
    }

    /// <summary>The side of the corner a warned item is drawn with.</summary>
    public const double WarningSide = 9;

    /// <summary>A triangle in the warning colour filling the bottom right corner of what can do nothing as it stands (rule R15).</summary>
    public static void WarningCorner(DrawingContext context, Rect body, Color warning)
    {
        double side = Math.Min(WarningSide, Math.Min(body.Width, body.Height));
        StreamGeometry corner = new();
        using (StreamGeometryContext figure = corner.Open())
        {
            figure.BeginFigure(new Point(body.Right, body.Bottom - side), true);
            figure.LineTo(new Point(body.Right, body.Bottom));
            figure.LineTo(new Point(body.Right - side, body.Bottom));
            figure.EndFigure(true);
        }

        context.DrawGeometry(Brush(warning), null, corner);
    }

    public static double ChipLeft(double x, double width)
    {
        double left = Math.Round(x - ChipWidth / 2);
        double last = Math.Max(0, width - ChipWidth);
        return Math.Clamp(left, 0, last);
    }

    /// <summary>The position line and its chip: a 1 px accent line down the height and the time on a 44 by 15 accent chip.</summary>
    public static void Position(DrawingContext context, double x, double height, double chipTop, string? label, Color accent, Color ink, double width = double.PositiveInfinity)
    {
        VerticalLine(context, accent, x, 0, height);
        if (label is null)
        {
            return;
        }

        double chipLeft = ChipLeft(x, width);
        Rect chip = new(chipLeft, chipTop, ChipWidth, ChipHeight);
        IBrush fill = Brush(accent);
        context.DrawRectangle(fill, null, chip, ChipRadius, ChipRadius);
        FormattedText text = Text(label, 10.5, ink, FontWeight.SemiBold);
        double left = chip.X + ((chip.Width - text.Width) / 2);
        double top = chip.Y + ((chip.Height - text.Height) / 2);
        context.DrawText(text, new Point(left, top));
    }

    /// <summary>Darkens the times before 0 and after one period of a repeating scale, where a looping curve repeats.</summary>
    public static void ShadeOutsidePeriod(DrawingContext context, TimelineViewModel timeline, Rect bounds, Color shade)
    {
        if (timeline.Scale.Period is not { } period)
        {
            return;
        }

        IBrush brush = Brush(shade);
        double start = timeline.Range.ToX(0);
        double end = timeline.Range.ToX(period);
        if (start > bounds.Left)
        {
            context.DrawRectangle(brush, null, new Rect(bounds.Left, bounds.Top, start - bounds.Left, bounds.Height));
        }

        if (end < bounds.Right)
        {
            context.DrawRectangle(brush, null, new Rect(end, bounds.Top, bounds.Right - end, bounds.Height));
        }
    }

    /// <summary>The grid of a lane: a line for each tick, phrases full, bars at 55% and beats at 22% of the line colour.</summary>
    public static void Grid(DrawingContext context, IReadOnlyList<TimeTick> ticks, TimeRange range, Rect row, Color line)
    {
        foreach (TimeTick tick in ticks)
        {
            double share = tick.Level switch
            {
                TickLevel.Section => 1,
                TickLevel.Major => 0.55,
                _ => 0.22,
            };
            Color color = ThemeColors.Fade(line, share);
            double x = range.ToX(tick.Time);
            VerticalLine(context, color, x, row.Top, row.Bottom);
        }
    }

    /// <summary>The time to show in the position chip: the playhead while playing, else the cursor.</summary>
    public static double PositionOf(TimelineViewModel timeline)
    {
        if (double.IsNaN(timeline.Playhead))
        {
            return timeline.Cursor;
        }

        return timeline.Playhead;
    }

    private static void Forget<TKey, TValue>(Dictionary<TKey, TValue> kept)
        where TKey : notnull
    {
        if (kept.Count >= MaxKept)
        {
            kept.Clear();
        }
    }
}
