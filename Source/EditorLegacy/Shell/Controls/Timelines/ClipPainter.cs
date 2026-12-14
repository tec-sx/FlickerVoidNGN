using Avalonia;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Core.Timelines;

namespace FlickerVoid.EditorLegacy.Controls.Timelines;

/// <summary>
/// A clip as the designs draw it: 5 px from the lane's top and bottom, radius 3, 20% of the lane's colour over the panel with a 55%
/// border, a 14 px title bar at 42%, and the waveform's peaks (the item's look, a float array) at 90% under it, only the share of
/// them the item plays when it is cut short. A repeated pass is
/// lighter at 72%, a dimmed one a dashed ghost at 32%, a selected one outlined in the text colour, a queued one dashed and pulsing.
/// One with choices has a triangle at the right of its title bar, 14 px wide, which opens them; one with a warning a corner in the
/// warning colour at its bottom right.
/// </summary>
public sealed class ClipPainter : ILaneItemPainter
{
    public const double Inset = 5;

    public const double Radius = 3;

    public const double TitleHeight = 14;

    /// <summary>The width of the place at the right of the title bar where the triangle of an item with choices is.</summary>
    public const double ChoicesWidth = 14;

    /// <summary>Where the triangle of an item with choices is, within its span.</summary>
    public static Rect FindChoices(Rect span)
    {
        double right = span.Right - 1;
        return new Rect(right - ChoicesWidth, span.Y + Inset, ChoicesWidth, TitleHeight);
    }

    public void Paint(DrawingContext context, TimelineItem item, Rect span, LanePaint paint)
    {
        Rect body = new(span.X, span.Y + Inset, Math.Max(span.Width - 1, 1), Math.Max(span.Height - (2 * Inset), 1));
        double opacity = 1;
        if (item.IsRepeat)
        {
            opacity = 0.72;
        }

        if (item.IsDimmed)
        {
            opacity = 0.32;
        }

        using DrawingContext.PushedState faded = context.PushOpacity(opacity);
        Color fill = ThemeColors.Mix(paint.Tint, paint.Panel, 0.2);
        Color border = ThemeColors.Mix(paint.Tint, paint.Panel, 0.55);
        bool dashed = item.IsDimmed || item.IsQueued;
        IPen outline = TimelineDrawing.Pen(border, 1, dashed);
        if (item.IsSelected)
        {
            outline = TimelineDrawing.Pen(paint.Text, 1, dashed);
        }

        Rect crisp = body.Deflate(0.5);
        context.DrawRectangle(TimelineDrawing.Brush(fill), null, body, Radius, Radius);
        using (context.PushClip(new RoundedRect(body, Radius)))
        {
            DrawTitle(context, item, body, paint);
            if (item.Look is float[] peaks)
            {
                Rect wave = new(body.X, body.Y + TitleHeight, body.Width, Math.Max(body.Height - TitleHeight, 0));
                DrawWave(context, peaks, wave, paint.Tint, item.LookShare);
            }

            if (item.Warning.Length > 0)
            {
                TimelineDrawing.WarningCorner(context, body, paint.Warning);
            }
        }

        context.DrawRectangle(null, outline, crisp, Radius, Radius);
        if (item.IsSelected)
        {
            IPen ring = TimelineDrawing.Pen(paint.Text, 1);
            context.DrawRectangle(null, ring, body.Inflate(0.5), Radius + 1, Radius + 1);
        }

        if (item.IsQueued)
        {
            Color glow = ThemeColors.Fade(paint.Tint, 0.2 + (0.35 * paint.Pulse));
            IPen halo = TimelineDrawing.Pen(glow, 3);
            context.DrawRectangle(null, halo, body.Inflate(2), Radius + 2, Radius + 2);
        }
    }

    private static void DrawTitle(DrawingContext context, TimelineItem item, Rect body, LanePaint paint)
    {
        double share = 0.42;
        Color textColor = paint.Text;
        if (item.IsRepeat)
        {
            share = 0.26;
            textColor = paint.MutedText;
        }

        Color bar = ThemeColors.Mix(paint.Tint, paint.Panel, share);
        Rect title = new(body.X, body.Y, body.Width, TitleHeight);
        context.DrawRectangle(TimelineDrawing.Brush(bar), null, title);
        if (item.HasChoices)
        {
            DrawTriangle(context, title, textColor);
        }

        string? label = item.Label;
        if (string.IsNullOrEmpty(label))
        {
            return;
        }

        double room = item.HasChoices ? ChoicesWidth : 0;
        FormattedText text = TimelineDrawing.Text(label, 10.5, textColor);
        text.MaxTextWidth = Math.Max(title.Width - 10 - room, 1);
        text.MaxLineCount = 1;
        text.Trimming = TextTrimming.CharacterEllipsis;
        double top = title.Y + ((TitleHeight - text.Height) / 2);
        context.DrawText(text, new Point(title.X + 5, top));
    }

    /// <summary>A triangle pointing down, 7 by 4 px, in the middle of the choices' place at the title bar's right.</summary>
    private static void DrawTriangle(DrawingContext context, Rect title, Color color)
    {
        double middle = title.Right - (ChoicesWidth / 2);
        double top = title.Y + ((TitleHeight - 4) / 2);
        StreamGeometry triangle = new();
        using (StreamGeometryContext shape = triangle.Open())
        {
            shape.BeginFigure(new Point(middle - 3.5, top), true);
            shape.LineTo(new Point(middle + 3.5, top));
            shape.LineTo(new Point(middle, top + 4));
            shape.EndFigure(true);
        }

        context.DrawGeometry(TimelineDrawing.Brush(color), null, triangle);
    }

    /// <summary>
    /// A bar every 2 px, 55% of the step wide, reaching up and down 44% of the height from the middle by the peak there, over the
    /// share of the peaks from their start that is shown.
    /// </summary>
    public static void DrawWave(DrawingContext context, float[] peaks, Rect wave, Color tint, double share = 1)
    {
        if (peaks.Length == 0 || wave.Height < 2 || wave.Width < 2)
        {
            return;
        }

        int count = Math.Max(4, (int)Math.Floor(wave.Width / 2));
        double step = wave.Width / count;
        Color color = ThemeColors.Fade(tint, 0.9);
        IPen pen = TimelineDrawing.Pen(color, step * 0.55);
        double middle = wave.Y + (wave.Height / 2);
        for (int index = 0; index < count; index++)
        {
            double along = (index + 0.5) / count;
            double from = share * index / count;
            double to = share * (index + 1) / count;
            float loudest = FindLoudest(peaks, from, to);
            double reach = Math.Min(loudest, 1) * wave.Height * 0.44;
            double x = wave.X + (along * wave.Width);
            context.DrawLine(pen, new Point(x, middle - reach), new Point(x, middle + reach));
        }
    }

    /// <summary>The loudest peak between two shares of the waveform, so a short drawing keeps the hits a sparse one would skip.</summary>
    private static float FindLoudest(float[] peaks, double from, double to)
    {
        int first = Math.Min(peaks.Length - 1, (int)(from * peaks.Length));
        int last = Math.Clamp((int)Math.Ceiling(to * peaks.Length), first + 1, peaks.Length);
        float loudest = 0;
        for (int index = first; index < last; index++)
        {
            loudest = Math.Max(loudest, peaks[index]);
        }

        return loudest;
    }
}
