using Avalonia;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Core.Timelines;

namespace FlickerVoid.EditorLegacy.Controls.Timelines;

/// <summary>
/// A marker as the designs draw it: at the lane's foot, a 9 px diamond in the lane's colour at its time and its name 5 px after it
/// in 10.5 px text, its icon before the name when it has one; a selected one ringed in the text colour with its name bold, a
/// repeated one at 38%, a hollow one (not sent there) only outlined in its colour.
/// </summary>
public sealed class MarkerPainter : ILaneItemPainter
{
    public const double Side = 9;

    public const double Height = 18;

    public const double IconSize = 10;

    public void Paint(DrawingContext context, TimelineItem item, Rect span, LanePaint paint)
    {
        double middle = span.Bottom - (Height / 2);
        Draw(context, item, new Point(span.X, middle), paint);
    }

    /// <summary>Draws the diamond centred on the point and the name after it.</summary>
    public static void Draw(DrawingContext context, TimelineItem item, Point centre, LanePaint paint)
    {
        double opacity = 1;
        if (item.IsRepeat || item.IsDimmed)
        {
            opacity = 0.38;
        }

        using DrawingContext.PushedState faded = context.PushOpacity(opacity);
        Geometry diamond = TimelineDrawing.Diamond(centre, Side);
        IPen? ring = null;
        if (item.IsSelected)
        {
            ring = TimelineDrawing.Pen(paint.Text, 1.5);
        }

        if (item.IsHollow)
        {
            IPen outline = TimelineDrawing.Pen(paint.Tint, 1.5);
            context.DrawGeometry(null, ring ?? outline, diamond);
        }
        else
        {
            context.DrawGeometry(TimelineDrawing.Brush(paint.Tint), ring, diamond);
        }
        if (string.IsNullOrEmpty(item.Label))
        {
            return;
        }

        FontWeight weight = FontWeight.Normal;
        if (item.IsSelected)
        {
            weight = FontWeight.SemiBold;
        }

        double left = centre.X + (Side / 2) + 5;
        if (LucideIcons.Find(item.Icon) is { } icon)
        {
            Matrix scale = Matrix.CreateScale(IconSize / 24, IconSize / 24) * Matrix.CreateTranslation(left, centre.Y - (IconSize / 2));
            using (context.PushTransform(scale))
            {
                context.DrawGeometry(null, TimelineDrawing.Pen(paint.Text, 2.2), icon);
            }

            left += IconSize + 3;
        }

        FormattedText text = TimelineDrawing.Text(item.Label, 10.5, paint.Text, weight);
        context.DrawText(text, new Point(left, centre.Y - (text.Height / 2)));
    }
}
