using System;

using Avalonia;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Vehicles;

/// <summary>The vehicle from the front in as hard a turn as its tyres hold, leaning on its springs, and beside it how it comes to rest after a bump.</summary>
public sealed class RideDrawing : VehicleDrawing
{
    private const double Ground = 96;
    private const double Middle = 72;

    public RideDrawing()
        : base(120)
    {
    }

    protected override void Draw(DrawingContext context, VehicleFile vehicle)
    {
        VehicleAxle[] axles = vehicle.Wheels.Axles;
        if (axles.Length == 0)
        {
            return;
        }

        System.Numerics.Vector2 low;
        System.Numerics.Vector2 high;
        VehicleReshape.GetSide(vehicle, out low, out high);
        double width = VehicleReshape.GetWidth(vehicle);
        double scale = Math.Min(76 / Math.Max(high.Y, 0.5), 96 / Math.Max(width, 0.4));
        double lean = VehicleFigures.GetLean(vehicle);
        bool rolls = VehicleFigures.RollsOver(vehicle);
        IPen guide = TimelineDrawing.Pen(Guide, 1);
        context.DrawLine(guide, new Point(8, Ground), new Point(136, Ground));
        double radius = vehicle.Wheels.Radius * scale;
        double tyre = Math.Max(vehicle.Wheels.Width * scale, 4);
        double half = axles[0].HalfTrack * scale;
        IBrush rubber = TimelineDrawing.Brush(ThemeColors.Find(this, "EditorDiagramBrush"));
        IPen edge = TimelineDrawing.Pen(Words, 1.2);
        double turned = lean;
        if (vehicle.Drive.Lean > 0)
        {
            turned = -lean;
        }

        // It leans about where its axles are; what leans into a turn does so about where it stands.
        double pivot = Ground - radius;
        if (vehicle.Drive.Lean > 0)
        {
            pivot = Ground;
        }

        Matrix round = Matrix.CreateTranslation(-Middle, -pivot) * Matrix.CreateRotation(turned * Math.PI / 180) * Matrix.CreateTranslation(Middle, pivot);
        Color color = Accent;
        if (rolls)
        {
            color = ThemeColors.Find(this, "EditorWarningBrush");
        }

        using (DrawingContext.PushedState leaning = context.PushTransform(round))
        {
            double bottom = Ground - (Math.Max(low.Y, 0.05) * scale);
            double top = Ground - (high.Y * scale);
            double waist = bottom - ((bottom - top) * 0.55);
            double side = width * scale / 2;
            StreamGeometry body = new StreamGeometry();
            using (StreamGeometryContext figure = body.Open())
            {
                figure.BeginFigure(new Point(Middle - side, bottom), true);
                figure.LineTo(new Point(Middle - side, waist));
                figure.LineTo(new Point(Middle - (side * 0.76), top));
                figure.LineTo(new Point(Middle + (side * 0.76), top));
                figure.LineTo(new Point(Middle + side, waist));
                figure.LineTo(new Point(Middle + side, bottom));
                figure.EndFigure(true);
            }

            context.DrawGeometry(TimelineDrawing.Brush(Plane), TimelineDrawing.Pen(color, 1.6), body);
            Point mass = new Point(Middle, Ground - (vehicle.CenterOfMass.Y * scale));
            context.DrawEllipse(TimelineDrawing.Brush(color), null, mass, 3, 3);
            if (vehicle.Drive.Lean > 0)
            {
                context.DrawRectangle(rubber, edge, new Rect(Middle - (tyre / 2), Ground - (radius * 2), tyre, radius * 2), 2, 2);
            }
        }

        if (vehicle.Drive.Lean <= 0)
        {
            context.DrawRectangle(rubber, edge, new Rect(Middle - half - (tyre / 2), Ground - (radius * 2), tyre, radius * 2), 2, 2);
            context.DrawRectangle(rubber, edge, new Rect(Middle + half - (tyre / 2), Ground - (radius * 2), tyre, radius * 2), 2, 2);
        }

        string words = lean.ToString("0.0") + "° in a hard turn";
        if (rolls)
        {
            words = "rolls before it slides";
        }

        LandscapeDrawing.Caption(context, words, Middle, 109, Words, 10);
        DrawBump(context, axles[0]);
    }

    // The front springs let go once: three seconds of it at most.
    private void DrawBump(DrawingContext context, VehicleAxle axle)
    {
        const double Left = 156;
        const double Right = DrawingWidth - 12;
        const double Rest = 52;
        const double Height = 30;
        const double Seconds = 2;
        const int Steps = 80;
        IPen guide = TimelineDrawing.Pen(Guide, 1);
        context.DrawLine(guide, new Point(Left, Rest), new Point(Right, Rest));
        StreamGeometry line = new StreamGeometry();
        double turning = Math.Tau * axle.Frequency;
        double damping = Math.Min(axle.Damping, 0.99);
        double bounces = turning * Math.Sqrt(1 - (damping * damping));
        using (StreamGeometryContext figure = line.Open())
        {
            for (int i = 0; i <= Steps; i++)
            {
                double seconds = Seconds * i / Steps;
                double fades = Math.Exp(-damping * turning * seconds);
                double up = fades * (Math.Cos(bounces * seconds) + (damping * turning / bounces * Math.Sin(bounces * seconds)));
                Point at = new Point(Left + ((double)i / Steps * (Right - Left)), Rest - (up * Height));
                if (i == 0)
                {
                    figure.BeginFigure(at, false);
                }
                else
                {
                    figure.LineTo(at);
                }
            }

            figure.EndFigure(false);
        }

        context.DrawGeometry(null, TimelineDrawing.Pen(Accent, 1.8), line);
        LandscapeDrawing.Caption(context, "after a bump, 2 s", (Left + Right) / 2, 109, Words, 10);
    }
}
