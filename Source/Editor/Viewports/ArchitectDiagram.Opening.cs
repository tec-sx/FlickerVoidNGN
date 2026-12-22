using System.Globalization;
using System.Numerics;

using Avalonia;
using Avalonia.Media;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Presentation.Architect.Making;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Viewports;

public sealed partial class ArchitectDiagram
{
    private const double PlanX = 193;

    private void DrawOpening(DrawingContext context, ArchitectMode mode, PlanOpening opening)
    {
        PlanWall? wall = mode.EditsDraft ? null : mode.Storey.FindWall(opening.Wall);
        float thickness = mode.Plan.Wall;
        float ceiling = Math.Max(mode.Storey.Height, opening.Height + opening.Lift);
        if (wall is not null)
        {
            thickness = mode.Plan.GetThickness(wall);
            ceiling = BuildingPlan.GetHeight(mode.Storey, wall);
        }

        OpeningShape shape = WallMaker.Resolve(opening, opening.Width, opening.Height, opening.Corners, ceiling);
        double width = shape.Width;
        double height = shape.Top - shape.Bottom;
        if (width <= 0 || height <= 0)
        {
            Label(context, "Opening outside the wall", 129, 95, _text);
            return;
        }

        PlanDoor? door = opening.Door;
        bool window = door is null && opening.Window;
        bool onFloor = shape.Bottom <= 0.001f;
        double centre = window ? 119 : 55;
        double measure = window ? 211 : 104;
        double frame = opening.Frame > 0.001f ? opening.Frame : 0;
        double trim = frame;
        Span<DoorLeaf> leaves = stackalloc DoorLeaf[2];
        int count = 0;
        if (door is not null)
        {
            count = DoorMaker.GetLeaves(in shape, thickness, door, leaves);
            if (leaves[0].Slides)
            {
                trim = Math.Max(trim, leaves[0].Top - height);
            }
        }

        double across = window ? 152 : 84;
        double scale = Math.Min(across / (width + 2 * trim), 119 / (height + 2 * trim));
        double half = width * scale / 2;
        double bottom = 91 + height * scale / 2;
        double top = 182 - bottom;
        double left = centre - half;
        double right = centre + half;
        Line(context, _guide, left, 16, left, bottom);
        Line(context, _guide, right, 16, right, bottom);
        Line(context, _guide, left, top, measure + 4, top);
        Line(context, _guide, left, bottom, measure + 4, bottom);
        Dimension(context, left, right, 20);
        string widthText = Metres(width);
        string heightText = Metres(height);
        Label(context, widthText, centre, 9, _text);
        Line(context, _measure, measure, top, measure, bottom);
        Line(context, _measure, measure - 3, top + 3, measure + 3, top - 3);
        Line(context, _measure, measure - 3, bottom + 3, measure + 3, bottom - 3);
        Matrix rotate = Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(measure + 12, 91);
        using (context.PushTransform(rotate))
        {
            Label(context, heightText, 0, 0, _text);
        }

        OpeningOutline.Write(in shape, _path);
        StreamGeometry outline = Elevation(_path, centre, bottom, scale, onFloor && !window);
        if (window && opening.Glass)
        {
            using (context.PushGeometryClip(outline))
            {
                Rect pane = new Rect(left, top, right - left, bottom - top);
                Glass(context, pane);
            }
        }

        if (frame > 0)
        {
            // The maker grows the trim out onto the wall. It never narrows the clear span.
            OpeningOutline.Grow(_path, opening.Frame, _left);
            StreamGeometry outside = Elevation(_left, centre, bottom, scale, onFloor);
            context.DrawGeometry(null, _edge, outside);
        }

        if (door is not null)
        {
            for (int i = 0; i < count; i++)
            {
                DrawLeaf(context, door, in shape, in leaves[i], centre, bottom, scale);
            }
        }

        IPen edge = frame > 0 ? _light : _edge;
        context.DrawGeometry(null, edge, outline);
        Dot(context, left, top);
        Dot(context, right, top);
        Dot(context, left, bottom);
        Dot(context, right, bottom);
        if (!window)
        {
            ReadOnlySpan<DoorLeaf> active = leaves.Slice(0, count);
            DrawPlan(context, door, active, frame, width, height);
        }
    }

    private static StreamGeometry Elevation(List<Vector2> path, double centre, double bottom, double scale, bool onFloor)
    {
        StreamGeometry outline = new StreamGeometry();
        using StreamGeometryContext shape = outline.Open();
        int start = 0;
        if (onFloor)
        {
            for (int i = 1; i < path.Count; i++)
            {
                if (path[i - 1].Y <= 0.001f && path[i].Y <= 0.001f)
                {
                    start = i;
                    break;
                }
            }
        }

        for (int i = 0; i < path.Count; i++)
        {
            Vector2 point = path[(start + i) % path.Count];
            double up = onFloor ? Math.Max(0, point.Y) : point.Y;
            Point here = new Point(centre + point.X * scale, bottom - up * scale);
            if (i == 0)
            {
                shape.BeginFigure(here, !onFloor);
            }
            else
            {
                shape.LineTo(here);
            }
        }

        shape.EndFigure(start == 0);
        return outline;
    }

    private void Glass(DrawingContext context, Rect pane)
    {
        context.DrawRectangle(_wash, null, pane);
        double glint = Math.Min(pane.Width, pane.Height) * 0.14;
        Point centre = pane.Center;
        Line(context, _measure, centre.X - glint, centre.Y + glint, centre.X + glint, centre.Y - glint);
        Line(context, _measure, centre.X, centre.Y + glint, centre.X + glint, centre.Y);
    }

    private void DrawLeaf(DrawingContext context, PlanDoor door, in OpeningShape shape, in DoorLeaf leaf,
        double centre, double bottom, double scale)
    {
        // Hinge and slide directions are named facing the side the door opens to.
        double facing = door.Outward ? -1 : 1;
        double x = centre + (facing > 0 ? leaf.Low : -leaf.High) * scale;
        double y = bottom - leaf.Top * scale;
        double width = (leaf.High - leaf.Low) * scale;
        double height = (leaf.Top - leaf.Bottom) * scale;
        Rect panel = new Rect(x, y, width, height);
        Geometry clip;
        if (leaf.Slides)
        {
            clip = new RectangleGeometry(panel);
        }
        else
        {
            float low = Math.Abs(leaf.Low);
            float high = Math.Abs(leaf.High);
            float half = Math.Max(low, high);
            float margin = shape.Width / 2 - half;
            OpeningShape inset = shape;
            for (int i = 0; i < PlanOpening.CornerCount; i++)
            {
                OpeningCorner corner = inset.GetCorner(i);
                corner.Across = Math.Max(0, corner.Across - margin);
                corner.Up = Math.Max(0, corner.Up - margin);
                inset.SetCorner(i, corner);
            }

            OpeningOutline.Write(-half, half, leaf.Bottom, leaf.Top, in inset, _left);
            clip = Elevation(_left, centre, bottom, scale, false);
        }

        using DrawingContext.PushedState clipped = context.PushGeometryClip(clip);
        context.DrawRectangle(_plane, _measure, panel);
        context.DrawRectangle(_wash, null, panel);
        if (leaf.HasWindow)
        {
            double start = facing > 0 ? leaf.WindowLow : -leaf.WindowHigh;
            Rect pane = new Rect(centre + start * scale, bottom - leaf.WindowTop * scale,
                (leaf.WindowHigh - leaf.WindowLow) * scale, (leaf.WindowTop - leaf.WindowBottom) * scale);
            context.DrawRectangle(_paper, _light, pane);
            if (door.Glass)
            {
                Glass(context, pane);
            }
        }
        else if (width > 10 && height > 16)
        {
            Rect upper = new Rect(x + width * 0.16, y + height * 0.11, width * 0.68, height * 0.34);
            Rect lower = new Rect(x + width * 0.16, y + height * 0.58, width * 0.68, height * 0.34);
            context.DrawRectangle(null, _measure, upper);
            context.DrawRectangle(null, _measure, lower);
        }

        double handleX = centre + leaf.Handle.X * scale * facing;
        double handleY = bottom - leaf.Handle.Y * scale;
        Point handle = new Point(handleX, handleY);
        context.DrawEllipse(_paper, _light, handle, 2.5, 2.5);
        double direction = handleX > panel.Center.X ? -1 : 1;
        double arm = Math.Min(9, width * 0.25);
        Line(context, _light, handleX, handleY, handleX + direction * arm, handleY);
    }

    private void DrawPlan(DrawingContext context, PlanDoor? door, ReadOnlySpan<DoorLeaf> leaves, double frame, double width, double height)
    {
        Line(context, _border, 127, 20, 127, 158);
        Label(context, "ELEVATION", 61, 175, _text, 10.5);
        if (door is null)
        {
            Label(context, "PLAN", PlanX, 175, _text, 10.5);
            string clear = Metres(width) + " clear";
            Label(context, clear, PlanX, 32, _accent);
            double scale = 82 / (width + 2 * frame);
            double half = width * scale / 2;
            DrawJambs(context, PlanX, 91, half, frame * scale);
            Line(context, _guide, PlanX - half, 46, PlanX - half, 135);
            Line(context, _guide, PlanX + half, 46, PlanX + half, 135);
            Dimension(context, PlanX - half, PlanX + half, 49);
            Line(context, _edge, PlanX, 66, PlanX, 125);
            Line(context, _edge, PlanX - 5, 71, PlanX, 66);
            Line(context, _edge, PlanX + 5, 71, PlanX, 66);
            Line(context, _edge, PlanX - 5, 120, PlanX, 125);
            Line(context, _edge, PlanX + 5, 120, PlanX, 125);
            Label(context, "Open passage", PlanX, 148, _text);
            return;
        }

        bool slide = leaves[0].Slides;
        bool section = slide ? leaves[0].Axis.Y > 0.5f : Math.Abs(leaves[0].Axis.X) > 0.5f;
        string projection = section ? "SECTION" : "PLAN";
        Label(context, projection, PlanX, 175, _text, 10.5);
        string action = door.Angle.ToString("0.###", CultureInfo.InvariantCulture) + "° swing";
        if (slide)
        {
            action = door.HasTwoLeaves ? "Slide apart" : "Slide " + door.Slide.ToString().ToLowerInvariant();
        }

        Label(context, action, PlanX, 32, _accent);
        double side = door.Outward ? -1 : 1;
        double span = section ? height : width;
        double travel = slide ? leaves[0].Open : 0;
        double over = 0;
        if (!slide)
        {
            double cosine = Math.Cos(leaves[0].Open);
            over = Math.Max(0, -cosine) * span;
        }

        double zoom = 82 / (span + 2 * frame + travel * leaves.Length + over);
        double baseLine = slide ? 100 : 100 - side * 32;
        double shift = 0;
        if (leaves.Length == 1)
        {
            if (slide)
            {
                double way = section ? -1 : leaves[0].Axis.X * side;
                shift = -way * travel * zoom / 2;
            }
            else
            {
                double hinge = section ? -1 : Math.Sign(leaves[0].Pivot.X * side);
                shift = -hinge * over * zoom / 2;
            }
        }

        Matrix place = Matrix.CreateTranslation(PlanX + shift, baseLine);
        if (section)
        {
            place = new Matrix(0, 1, 1, 0, PlanX + baseLine - 100, 100 + shift);
        }

        using DrawingContext.PushedState transform = context.PushTransform(place);
        DrawJambs(context, 0, 0, span * zoom / 2, frame * zoom);
        for (int i = 0; i < leaves.Length; i++)
        {
            DoorLeaf leaf = leaves[i];
            if (slide)
            {
                double middle = section ? 0 : leaf.Pivot.X * side;
                double move = section ? -leaf.Open : leaf.Axis.X * side * leaf.Open;
                DrawSlide(context, middle * zoom, move * zoom, side);
            }
            else
            {
                double pivot = section ? span / 2 - leaf.Pivot.Y : leaf.Pivot.X * side;
                double free = section ? span / 2 - leaf.Free.Y : leaf.Free.X * side;
                double depth = (leaf.Far - leaf.Near) * zoom;
                DrawSwing(context, pivot * zoom, (free - pivot) * zoom, side, leaf.Open, depth);
            }
        }
    }

    private void DrawJambs(DrawingContext context, double centre, double y, double half, double trim)
    {
        double start = centre - half;
        double end = centre + half;
        Rect left = new Rect(start - trim - 14, y - 7, 14, 14);
        Rect right = new Rect(end + trim, y - 7, 14, 14);
        context.DrawRectangle(_plane, _measure, left);
        context.DrawRectangle(_plane, _measure, right);
        if (trim > 0)
        {
            Rect first = new Rect(start - trim, y - 8, trim, 16);
            Rect last = new Rect(end, y - 8, trim, 16);
            context.DrawRectangle(_accent, null, first);
            context.DrawRectangle(_accent, null, last);
        }

        Line(context, _guide, start, y, end, y);
    }

    private void DrawSlide(DrawingContext context, double centre, double move, double side)
    {
        double half = Math.Abs(move) / 2;
        double y = side * 12;
        Line(context, _edge, centre - half, y, centre + half, y);
        Rect target = new Rect(centre + move - half, y - 2, half * 2, 4);
        context.DrawRectangle(null, _dashes, target);
        double arrow = y + 10 * side;
        double tip = centre + move;
        double tail = tip - Math.Sign(move) * 4;
        Line(context, _edge, centre, arrow, tip, arrow);
        Line(context, _edge, tail, arrow - 4, tip, arrow);
        Line(context, _edge, tail, arrow + 4, tip, arrow);
    }

    private void DrawSwing(DrawingContext context, double pivot, double arm, double side, double angle, double thickness)
    {
        double radius = Math.Abs(arm);
        Point hinge = new Point(pivot, 0);
        Point start = new Point(pivot + arm, 0);
        Point end = new Point(pivot + arm * Math.Cos(angle), side * radius * Math.Sin(angle));
        Size size = new Size(radius, radius);
        SweepDirection sweep = side * arm < 0 ? SweepDirection.CounterClockwise : SweepDirection.Clockwise;
        StreamGeometry arc = new StreamGeometry();
        using (StreamGeometryContext path = arc.Open())
        {
            path.BeginFigure(hinge, true);
            path.LineTo(start);
            path.ArcTo(end, size, 0, false, sweep);
            path.EndFigure(false);
        }

        context.DrawGeometry(_wash, _dashes, arc);
        double stroke = Math.Clamp(thickness, 2, 7);
        Pen leaf = new Pen(_accent, stroke);
        context.DrawLine(leaf, hinge, end);
        Dot(context, pivot, 0);
    }
}
