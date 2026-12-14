using Avalonia;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Core.Timelines;

namespace FlickerVoid.EditorLegacy.Controls.Timelines;

/// <summary>
/// A block of a shot layer, 5 px from the lane's top and bottom (in its row when blocks stack), radius 3: 22% of the colour over the
/// panel with a 1 px border and a 3 px left edge in the colour, the share played filled at 45% while it plays. Queued, it also gets a
/// dashed 2 px border and a 3 px glow that pulses on the beat. The name is 10.5 px semi-bold in the text colour with a panel halo. One
/// with a warning has a corner in the warning colour at its bottom right.
/// </summary>
public sealed class ShotPainter : ILaneItemPainter
{
    public const double Inset = 5;

    public const double Gap = 2;

    public const double IconSize = 10;

    public void Paint(DrawingContext context, TimelineItem item, Rect span, LanePaint paint)
    {
        Rect body = FindBody(item, span);
        DrawBlock(context, item, body, paint);
        if (item.IsQueued)
        {
            DrawQueued(context, body, paint);
        }

        if (item.IsSelected)
        {
            IPen ring = TimelineDrawing.Pen(paint.Text, 1);
            context.DrawRectangle(null, ring, body.Inflate(1.5), ClipPainter.Radius + 1, ClipPainter.Radius + 1);
        }

        using (context.PushClip(body))
        {
            DrawLabel(context, item, body, paint);
        }
    }

    /// <summary>The part of the span a shot takes: its row of the lane's stacked rows, inside the lane's insets.</summary>
    public static Rect FindBody(TimelineItem item, Rect span)
    {
        int rows = Math.Max(item.Rows, 1);
        double room = Math.Max(span.Height - (2 * Inset) - ((rows - 1) * Gap), rows);
        double height = room / rows;
        double top = span.Y + Inset + (item.Row * (height + Gap));
        return new Rect(span.X, top, Math.Max(span.Width - 1, 1), height);
    }

    private static void DrawBlock(DrawingContext context, TimelineItem item, Rect body, LanePaint paint)
    {
        Color fill = ThemeColors.Mix(paint.Tint, paint.Panel, 0.22);
        context.DrawRectangle(TimelineDrawing.Brush(fill), null, body, ClipPainter.Radius, ClipPainter.Radius);
        using (context.PushClip(new RoundedRect(body, ClipPainter.Radius)))
        {
            double played = double.IsNaN(item.Progress) ? 0 : Math.Clamp(item.Progress, 0, 1);
            Rect done = new(body.X, body.Y, body.Width * played, body.Height);
            Color share = ThemeColors.Fade(paint.Tint, 0.45);
            context.DrawRectangle(TimelineDrawing.Brush(share), null, done);
            if (item.Look is float[] peaks)
            {
                using DrawingContext.PushedState faint = context.PushOpacity(0.5);
                ClipPainter.DrawWave(context, peaks, body, paint.Tint);
            }

            Rect edge = new(body.X, body.Y, 3, body.Height);
            context.DrawRectangle(TimelineDrawing.Brush(paint.Tint), null, edge);
            if (item.Warning.Length > 0)
            {
                TimelineDrawing.WarningCorner(context, body, paint.Warning);
            }
        }

        IPen border = TimelineDrawing.Pen(paint.Tint, 1);
        context.DrawRectangle(null, border, body.Deflate(0.5), ClipPainter.Radius, ClipPainter.Radius);
    }

    private static void DrawQueued(DrawingContext context, Rect body, LanePaint paint)
    {
        Color glow = ThemeColors.Fade(paint.Tint, 0.28 * (0.55 + (0.45 * paint.Pulse)));
        IPen halo = TimelineDrawing.Pen(glow, 3);
        context.DrawRectangle(null, halo, body.Inflate(1.5), ClipPainter.Radius + 1.5, ClipPainter.Radius + 1.5);
        Pen dashed = new(TimelineDrawing.Brush(paint.Tint), 2) { DashStyle = new DashStyle([3, 2], 0) };
        context.DrawRectangle(null, dashed, body.Deflate(1), ClipPainter.Radius, ClipPainter.Radius);
    }

    /// <summary>The icon, when it has one, and the name, 6 px in and in the middle of the body's height.</summary>
    private static void DrawLabel(DrawingContext context, TimelineItem item, Rect body, LanePaint paint)
    {
        if (string.IsNullOrEmpty(item.Label))
        {
            return;
        }

        double left = body.X + 6;
        double middle = body.Y + (body.Height / 2);
        if (LucideIcons.Find(item.Icon) is { } icon)
        {
            Rect box = new(left, middle - (IconSize / 2), IconSize, IconSize);
            Matrix scale = Matrix.CreateScale(IconSize / 24, IconSize / 24) * Matrix.CreateTranslation(box.X, box.Y);
            using (context.PushTransform(scale))
            {
                IPen stroke = TimelineDrawing.Pen(paint.Text, 2.4);
                context.DrawGeometry(null, stroke, icon);
            }

            left += IconSize + 4;
        }

        FormattedText text = TimelineDrawing.Text(item.Label, 10.5, paint.Text, FontWeight.SemiBold);
        text.MaxLineCount = 1;
        Point at = new(left, middle - (text.Height / 2));
        Geometry? outline = text.BuildGeometry(at);
        if (outline is not null)
        {
            Color haloColor = ThemeColors.Fade(paint.Panel, 0.8);
            Pen halo = new(TimelineDrawing.Brush(haloColor), 3) { LineJoin = PenLineJoin.Round };
            context.DrawGeometry(null, halo, outline);
        }

        context.DrawText(text, at);
    }
}
