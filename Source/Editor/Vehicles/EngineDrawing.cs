using System;
using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Inspector;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Vehicles;

/// <summary>
/// The engine over the vehicle's speed: its torque, whose points are dragged, added by a double click and taken out by a right one, how
/// hard it pulls on the road with the wheels' hold as a dashed line, and the revolutions one hears as a saw of its gears.
/// </summary>
public sealed class EngineDrawing : VehicleDrawing
{
    private const int MostPoints = 8;
    private const double Left = 12;
    private const double Right = DrawingWidth - 12;
    private const double Top = 22;
    private const double Foot = 112;
    private const double GearFoot = 136;
    private const double Near = 9;
    private const float RoundSpeed = 20;

    private Vector2[] _points = Array.Empty<Vector2>();
    private int _held = -1;
    private int _hovered = -1;

    public EngineDrawing()
        : base(158)
    {
    }

    /// <summary>Raised with the curve's points as one drags them.</summary>
    public event Action<Vector2[]>? CurveChanged;

    protected override void Draw(DrawingContext context, VehicleFile vehicle)
    {
        VehicleDrive drive = vehicle.Drive;
        Vector2[] curve = VehicleFigures.GetCurve(drive);
        float top = GetTop(drive);
        float standing = VehicleFigures.GetPull(vehicle, 0);
        float most = VehicleFigures.GetHeld(vehicle);
        most = MathF.Max(standing, most) * 1.1f;
        StreamGeometry torque = new StreamGeometry();
        StreamGeometry under = new StreamGeometry();
        StreamGeometry pull = new StreamGeometry();
        const int Steps = 60;
        using (StreamGeometryContext line = torque.Open())
        using (StreamGeometryContext fill = under.Open())
        using (StreamGeometryContext road = pull.Open())
        {
            fill.BeginFigure(new Point(Left, Foot), true);
            for (int i = 0; i <= Steps; i++)
            {
                float share = (float)i / Steps;
                Point at = Place(new Vector2(share, VehicleFigures.GetTorque(curve, share)));
                double pulled = VehicleFigures.GetPull(vehicle, share * top) / most;
                Point way = new Point(at.X, Foot - (pulled * (Foot - Top)));
                if (i == 0)
                {
                    line.BeginFigure(at, false);
                    road.BeginFigure(way, false);
                }
                else
                {
                    line.LineTo(at);
                    road.LineTo(way);
                }

                fill.LineTo(at);
            }

            fill.LineTo(new Point(Right, Foot));
            fill.EndFigure(true);
            line.EndFigure(false);
            road.EndFigure(false);
        }

        context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(Plane, 0.45)), null, under);
        double held = Foot - (VehicleFigures.GetHeld(vehicle) / most * (Foot - Top));
        IPen hold = TimelineDrawing.Pen(ThemeColors.Fade(Words, 0.55), 1, true);
        context.DrawLine(hold, new Point(Left, held), new Point(Right, held));
        context.DrawGeometry(null, TimelineDrawing.Pen(ThemeColors.Fade(Words, 0.8), 1.4), pull);
        context.DrawGeometry(null, TimelineDrawing.Pen(Accent, 1.8), torque);
        for (int i = 0; i < curve.Length; i++)
        {
            double size = 3.4;
            if (i == _held || i == _hovered)
            {
                size = 5;
            }

            context.DrawEllipse(TimelineDrawing.Brush(Accent), null, Place(curve[i]), size, size);
        }

        DrawGears(context, vehicle.Sounds.Gears);
        LandscapeDrawing.Caption(context, "Torque", 32, 11, Accent, 10);
        LandscapeDrawing.Caption(context, "Pull on the road", 98, 11, Words, 10);
        LandscapeDrawing.Caption(context, "- - tyres hold", 176, 11, ThemeColors.Fade(Words, 0.7), 10);
        for (int i = 0; i <= 4; i++)
        {
            double x = Left + (i / 4.0 * (Right - Left));
            double speed = top * i / 4 * VehicleFigures.KilometresAnHour;
            double inside = Math.Clamp(x, 18, DrawingWidth - 24);
            string text = speed.ToString("0");
            if (i == 4)
            {
                text += " km/h";
            }

            LandscapeDrawing.Caption(context, text, inside, 148, Words, 10);
        }
    }

    // A little past its top speed, at a number whose quarters read well.
    private static float GetTop(VehicleDrive drive)
    {
        float most = drive.TopSpeed * VehicleFigures.KilometresAnHour * 1.05f;
        return MathF.Ceiling(most / RoundSpeed) * RoundSpeed / VehicleFigures.KilometresAnHour;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Vehicle is null)
        {
            return;
        }

        Point at = e.GetPosition(this) / Scale;
        PointerPointProperties pressed = e.GetCurrentPoint(this).Properties;
        _points = (Vector2[])VehicleFigures.GetCurve(Vehicle.Drive).Clone();
        int found = Find(at);
        if (pressed.IsRightButtonPressed)
        {
            // The first and the last hold the curve's ends.
            if (found > 0 && found < _points.Length - 1)
            {
                Take(found);
            }

            return;
        }

        if (found < 0 && e.ClickCount == 2 && _points.Length < MostPoints)
        {
            Put(at);
            return;
        }

        if (found >= 0)
        {
            _held = found;
            e.Pointer.Capture(this);
            RaiseEvent(new RoutedEventArgs(DragNumberBox.DragStartedEvent));
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (Vehicle is null)
        {
            return;
        }

        Point at = e.GetPosition(this) / Scale;
        if (_held < 0)
        {
            _points = VehicleFigures.GetCurve(Vehicle.Drive);
            int found = Find(at);
            if (found != _hovered)
            {
                _hovered = found;
                InvalidateVisual();
            }

            return;
        }

        Vector2 point = Read(at);
        float least = 0;
        float most = 1;
        if (_held > 0)
        {
            least = _points[_held - 1].X + 0.02f;
        }

        if (_held < _points.Length - 1)
        {
            most = _points[_held + 1].X - 0.02f;
        }

        // The ends stay at standing still and at the redline.
        if (_held == 0)
        {
            most = 0;
        }

        if (_held == _points.Length - 1)
        {
            least = 1;
        }

        point.X = Math.Clamp(point.X, least, most);
        _points[_held] = point;
        CurveChanged?.Invoke((Vector2[])_points.Clone());
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_held < 0)
        {
            return;
        }

        _held = -1;
        e.Pointer.Capture(null);
        RaiseEvent(new RoutedEventArgs(DragNumberBox.DragCompletedEvent));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hovered = -1;
        InvalidateVisual();
    }

    private static Point Place(Vector2 point)
    {
        return new Point(Left + (point.X * (Right - Left)), Foot - (point.Y * (Foot - Top - 8)));
    }

    private static Vector2 Read(Point at)
    {
        double share = (at.X - Left) / (Right - Left);
        double torque = (Foot - at.Y) / (Foot - Top - 8);
        return new Vector2((float)Math.Round(Math.Clamp(share, 0, 1), 2), (float)Math.Round(Math.Clamp(torque, 0.05, 1), 2));
    }

    private void DrawGears(DrawingContext context, int gears)
    {
        const double Height = 16;
        IPen line = TimelineDrawing.Pen(Guide, 1.2);
        for (int i = 0; i < gears; i++)
        {
            double from = Left + ((double)i / gears * (Right - Left));
            double to = Left + ((double)(i + 1) / gears * (Right - Left));
            double low = GearFoot;
            if (i > 0)
            {
                low = GearFoot - (Height * i / (i + 1));
            }

            context.DrawLine(line, new Point(from, low), new Point(to, GearFoot - Height));
            if (i + 1 < gears)
            {
                context.DrawLine(line, new Point(to, GearFoot - Height), new Point(to, GearFoot - (Height * (i + 1) / (i + 2))));
            }
        }
    }

    private int Find(Point at)
    {
        for (int i = 0; i < _points.Length; i++)
        {
            Point away = Place(_points[i]) - at;
            if (Math.Sqrt((away.X * away.X) + (away.Y * away.Y)) < Near)
            {
                return i;
            }
        }

        return -1;
    }

    private void Put(Point at)
    {
        Vector2 point = Read(at);
        int next = 0;
        while (next < _points.Length && _points[next].X < point.X)
        {
            next++;
        }

        Vector2[] more = new Vector2[_points.Length + 1];
        Array.Copy(_points, more, next);
        more[next] = point;
        Array.Copy(_points, next, more, next + 1, _points.Length - next);
        CurveChanged?.Invoke(more);
    }

    private void Take(int point)
    {
        Vector2[] fewer = new Vector2[_points.Length - 1];
        Array.Copy(_points, fewer, point);
        Array.Copy(_points, point + 1, fewer, point, fewer.Length - point);
        CurveChanged?.Invoke(fewer);
    }
}
