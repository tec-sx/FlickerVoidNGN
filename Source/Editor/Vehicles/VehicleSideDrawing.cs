using System;
using System.Numerics;

using Avalonia;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Vehicles;

/// <summary>The vehicle from its left side, as its parts make it, with its length, its height, what lies between its axles and the middle of its mass.</summary>
public sealed class VehicleSideDrawing : VehicleDrawing
{
    private const double Left = 14;
    private const double Right = DrawingWidth - 44;
    private const double Top = 14;
    private const double Ground = 104;

    public VehicleSideDrawing()
        : base(148)
    {
    }

    protected override void Draw(DrawingContext context, VehicleFile vehicle)
    {
        Vector2 low;
        Vector2 high;
        VehicleReshape.GetSide(vehicle, out low, out high);
        double length = Math.Max(high.X - low.X, 0.1);
        double height = Math.Max(high.Y, 0.1);
        double scale = Math.Min((Right - Left) / length, (Ground - Top) / height);
        double middle = (Left + Right) / 2;
        double center = (low.X + high.X) / 2;
        IPen ground = TimelineDrawing.Pen(Guide, 1);
        context.DrawLine(ground, new Point(6, Ground), new Point(DrawingWidth - 6, Ground));
        IBrush body = TimelineDrawing.Brush(Plane);
        IPen edge = TimelineDrawing.Pen(ThemeColors.Fade(Words, 0.28), 0.6);
        IBrush glass = TimelineDrawing.Brush(ThemeColors.Fade(Words, 0.22));
        Span<Vector2> outline = stackalloc Vector2[VehiclePiece.MostPoints];
        for (int i = 0; i < vehicle.Parts.Length; i++)
        {
            VehiclePiece[] pieces = vehicle.Parts[i].Pieces;
            for (int piece = 0; piece < pieces.Length; piece++)
            {
                int count = VehicleReshape.WriteOutline(in pieces[piece], outline);
                StreamGeometry shape = new StreamGeometry();
                using (StreamGeometryContext figure = shape.Open())
                {
                    for (int point = 0; point < count; point++)
                    {
                        Point at = Place(outline[point]);
                        if (point == 0)
                        {
                            figure.BeginFigure(at, true);
                        }
                        else
                        {
                            figure.LineTo(at);
                        }
                    }

                    figure.EndFigure(true);
                }

                IBrush fill = body;
                if (pieces[piece].Material == "glass")
                {
                    fill = glass;
                }

                context.DrawGeometry(fill, edge, shape);
            }
        }

        DrawWheels(context, vehicle, scale);
        Point mass = Place(new Vector2(vehicle.CenterOfMass.Z, vehicle.CenterOfMass.Y));
        IPen marked = TimelineDrawing.Pen(Accent, 1.4);
        context.DrawEllipse(null, marked, mass, 4.5, 4.5);
        context.DrawLine(marked, mass - new Point(7, 0), mass + new Point(7, 0));
        context.DrawLine(marked, mass - new Point(0, 7), mass + new Point(0, 7));
        VehicleAxle[] axles = vehicle.Wheels.Axles;
        if (axles.Length > 1)
        {
            double rear = Place(new Vector2(axles[axles.Length - 1].Z, 0)).X;
            double front = Place(new Vector2(axles[0].Z, 0)).X;
            LandscapeDrawing.Measure(context, Accent, Words, rear, front, Ground + 9, VehicleReshape.GetWheelbase(vehicle).ToString("0.00") + " m");
        }

        double back = Place(low).X;
        double nose = Place(high).X;
        LandscapeDrawing.Measure(context, Guide, Words, back, nose, Ground + 28, length.ToString("0.00") + " m");
        double roof = Place(high).Y;
        double beside = nose + 9;
        IPen guide = TimelineDrawing.Pen(Guide, 1);
        context.DrawLine(guide, new Point(beside, roof), new Point(beside, Ground));
        context.DrawLine(guide, new Point(beside - 4, roof), new Point(beside + 4, roof));
        LandscapeDrawing.Caption(context, height.ToString("0.00"), beside + 17, (roof + Ground) / 2, Words, 10);

        Point Place(Vector2 point)
        {
            return new Point(middle + ((point.X - center) * scale), Ground - (point.Y * scale));
        }
    }

    private void DrawWheels(DrawingContext context, VehicleFile vehicle, double scale)
    {
        Vector2 low;
        Vector2 high;
        VehicleReshape.GetSide(vehicle, out low, out high);
        double middle = (Left + Right) / 2;
        double center = (low.X + high.X) / 2;
        IBrush tyre = TimelineDrawing.Brush(ThemeColors.Find(this, "EditorDiagramBrush"));
        IBrush rim = TimelineDrawing.Brush(ThemeColors.Fade(Words, 0.35));
        double radius = vehicle.Wheels.Radius * scale;
        for (int i = 0; i < vehicle.Wheels.Axles.Length; i++)
        {
            VehicleAxle axle = vehicle.Wheels.Axles[i];
            Point at = new Point(middle + ((axle.Z - center) * scale), Ground - radius);
            Color color = Words;
            if (axle.Driven)
            {
                color = Accent;
            }

            context.DrawEllipse(tyre, TimelineDrawing.Pen(color, 1.6), at, radius, radius);
            context.DrawEllipse(rim, null, at, radius * 0.5, radius * 0.5);
        }
    }
}
