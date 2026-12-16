using Avalonia;
using Avalonia.Media;

using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Core.Timelines;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Editor.Assets.Clips;

/// <summary>A curve's line through its keys, from its lowest value at the lane's foot to its highest at its top, in the lane's colour.</summary>
public sealed class CurvePainter : ILaneItemPainter
{
    private const double Inset = 5;
    private const int SmoothSteps = 12;

    public void Paint(DrawingContext context, TimelineItem item, Rect span, LanePaint paint)
    {
        if (item.Look is not CurveLook { Points.Count: > 0 } look)
        {
            return;
        }

        double lowest = look.Points.Min(static point => point.Value);
        double highest = look.Points.Max(static point => point.Value);
        double range = highest - lowest;
        double top = span.Top + Inset;
        double height = Math.Max(span.Height - (2 * Inset), 1);
        StreamGeometry geometry = new();
        using (StreamGeometryContext line = geometry.Open())
        {
            Point first = ToPoint(look.Points[0].Time, look.Points[0].Value);
            line.BeginFigure(first, isFilled: false);
            for (int index = 1; index < look.Points.Count; index++)
            {
                CurvePoint from = look.Points[index - 1];
                CurvePoint to = look.Points[index];
                AddSegment(line, from, to);
            }

            line.EndFigure(isClosed: false);
        }

        Pen pen = new(new SolidColorBrush(paint.Tint), 1.5);
        context.DrawGeometry(null, pen, geometry);

        Point ToPoint(double time, double value)
        {
            double x = span.X + ((time - item.Start) * paint.PixelsPerUnit);
            double share = range > 0 ? (value - lowest) / range : 0.5;
            double y = top + ((1 - share) * height);
            return new Point(x, y);
        }

        void AddSegment(StreamGeometryContext line, CurvePoint from, CurvePoint to)
        {
            switch (from.Shape)
            {
                case KeyShape.Step:
                    Point held = ToPoint(to.Time, from.Value);
                    Point stepped = ToPoint(to.Time, to.Value);
                    line.LineTo(held);
                    line.LineTo(stepped);
                    break;
                case KeyShape.Smooth:
                    for (int step = 1; step <= SmoothSteps; step++)
                    {
                        double amount = step / (double)SmoothSteps;
                        double eased = amount * amount * (3 - (2 * amount));
                        double time = from.Time + ((to.Time - from.Time) * amount);
                        double value = from.Value + ((to.Value - from.Value) * eased);
                        Point smooth = ToPoint(time, value);
                        line.LineTo(smooth);
                    }

                    break;
                default:
                    Point straight = ToPoint(to.Time, to.Value);
                    line.LineTo(straight);
                    break;
            }
        }
    }
}
