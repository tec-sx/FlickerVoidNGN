using System;

using Avalonia;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Vehicles;

/// <summary>The vehicle on the road from above: the circle it turns in at full lock, and how far it needs from 50 km/h to a stand.</summary>
public sealed class RoadDrawing : VehicleDrawing
{
    private const float Speed = 50 / VehicleFigures.KilometresAnHour;
    private const double Middle = 60;

    public RoadDrawing()
        : base(120)
    {
    }

    protected override void Draw(DrawingContext context, VehicleFile vehicle)
    {
        float circle = VehicleFigures.GetTurningCircle(vehicle);
        float braking = VehicleFigures.GetBraking(vehicle, Speed);
        double width = VehicleReshape.GetWidth(vehicle);
        System.Numerics.Vector2 low;
        System.Numerics.Vector2 high;
        VehicleReshape.GetSide(vehicle, out low, out high);
        double length = high.X - low.X;

        // Both sides of the drawing at one scale, so a wide circle and a long way read against each other.
        double scale = Math.Min(92 / Math.Max(circle, 6), 158 / Math.Max(braking + (length * 2), 10));
        double radius = circle * scale / 2;
        IPen way = TimelineDrawing.Pen(Accent, 1.8);
        IBrush body = TimelineDrawing.Brush(Plane);
        IPen edge = TimelineDrawing.Pen(Words, 1);
        Point middle = new Point(62, Middle);
        if (circle > 0)
        {
            context.DrawEllipse(null, way, middle, radius, radius);
            Rect car = new Rect(middle.X - radius - (width * scale / 2), middle.Y - (length * scale / 2), width * scale, length * scale);
            context.DrawRectangle(body, edge, car, 2, 2);
            LandscapeDrawing.Caption(context, circle.ToString("0.0") + " m", middle.X, middle.Y, Words, 11);
        }

        double start = 128;
        double end = start + (length * scale) + (braking * scale);
        Rect moving = new Rect(start, Middle - (width * scale / 2), length * scale, width * scale);
        Rect standing = moving.WithX(end);
        IPen ghost = TimelineDrawing.Pen(ThemeColors.Fade(Words, 0.5), 1, true);
        context.DrawRectangle(null, ghost, moving, 2, 2);
        context.DrawRectangle(body, edge, standing, 2, 2);
        IPen mark = TimelineDrawing.Pen(ThemeColors.Fade(Accent, 0.7), 1.6);
        double side = width * scale * 0.36;
        context.DrawLine(mark, new Point(moving.Right, Middle - side), new Point(standing.X, Middle - side));
        context.DrawLine(mark, new Point(moving.Right, Middle + side), new Point(standing.X, Middle + side));
        LandscapeDrawing.Measure(context, Guide, Words, moving.Right, Math.Max(standing.X, moving.Right + 4), 88, braking.ToString("0") + " m");
        LandscapeDrawing.Caption(context, "50 km/h to a stand", (moving.Right + standing.X) / 2 + 10, 24, Words, 10);
    }
}
