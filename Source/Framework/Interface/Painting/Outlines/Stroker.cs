using System;
using System.Numerics;

namespace Straylight.Framework.Painting.Outlines;

/// <summary>
/// Turns a line drawn along an outline into the outline of that line, which fills as any other: one side of it out, the other back,
/// curves cut until each half turns little enough that a curve beside it is as good as exact. Kept, it allocates nothing once grown.
/// </summary>
public sealed class Stroker
{
    /// <summary>Curves turn at most this much before they are cut in two: the cosine of 22.5 degrees.</summary>
    private const float LeastCosine = 0.9238795f;

    private const int MostCuts = 10;

    /// <summary>A sharp corner reaches out this many half widths at most.</summary>
    private const float SharpLimit = 4;

    private Curve[] _pieces = new Curve[64];
    private int _count;

    /// <summary>What bends tighter than the line is wide cover on their inner side, three corners each, added once the line is closed.</summary>
    private Vector2[] _wedges = new Vector2[24];
    private int _wedgeCount;

    /// <summary>Adds the line along every contour of an outline to a target, filled as contours turn.</summary>
    public void Add(Outline outline, in Stroke stroke, Outline target)
    {
        float half = stroke.Width / 2;
        if (!(half > 0))
        {
            return;
        }

        ReadOnlySpan<Curve> curves = outline.Curves;
        ReadOnlySpan<Contour> contours = outline.Contours;
        for (int i = 0; i < contours.Length; i++)
        {
            ref readonly Contour contour = ref contours[i];
            _count = 0;
            _wedgeCount = 0;
            for (int index = 0; index < contour.Count; index++)
            {
                Cut(curves[contour.First + index], MostCuts);
            }

            if (_count == 0)
            {
                AddDot(curves[contour.First].Start, half, stroke.Ends, target);
                continue;
            }

            if (contour.IsClosed)
            {
                AddSide(half, false, true, stroke.Joins, target);
                target.Close();
                AddSide(half, true, true, stroke.Joins, target);
                target.Close();
                AddWedges(target);
                continue;
            }

            AddSide(half, false, false, stroke.Joins, target);
            Curve last = _pieces[_count - 1];
            Vector2 forward = Vector2.Normalize(last.GetEndDirection());
            AddEnd(last.End, forward, half, stroke.Ends, target);
            AddSide(half, true, false, stroke.Joins, target);
            Curve first = _pieces[0];
            Vector2 back = -Vector2.Normalize(first.GetStartDirection());
            AddEnd(first.Start, back, half, stroke.Ends, target);
            target.Close();
            AddWedges(target);
        }
    }

    private static Vector2 GetSide(Vector2 direction, float half)
    {
        Vector2 unit = Vector2.Normalize(direction);
        return new Vector2(unit.Y, -unit.X) * half;
    }

    private static float Cross(Vector2 left, Vector2 right)
    {
        return (left.X * right.Y) - (left.Y * right.X);
    }

    /// <summary>A line of no length: a dot when its ends are round or square, nothing when they are flat.</summary>
    private static void AddDot(Vector2 point, float half, LineEndType ends, Outline target)
    {
        if (ends == LineEndType.Flat)
        {
            return;
        }

        if (ends == LineEndType.Round)
        {
            Vector2 start = point + new Vector2(half, 0);
            target.MoveTo(start);
            target.AddArc(point, new Vector2(half, 0), new Vector2(0, half), 0, 2 * MathF.PI, start);
            target.Close();
            return;
        }

        target.MoveTo(point + new Vector2(-half, -half));
        target.LineTo(point + new Vector2(half, -half));
        target.LineTo(point + new Vector2(half, half));
        target.LineTo(point + new Vector2(-half, half));
        target.Close();
    }

    /// <summary>From the side the pen arrived on round the end to the other side.</summary>
    private static void AddEnd(Vector2 point, Vector2 direction, float half, LineEndType ends, Outline target)
    {
        Vector2 side = GetSide(direction, half);
        Vector2 other = point - side;
        if (ends == LineEndType.Round)
        {
            float from = MathF.Atan2(side.Y, side.X);
            target.AddArc(point, new Vector2(half, 0), new Vector2(0, half), from, MathF.PI, other);
            return;
        }

        if (ends == LineEndType.Square)
        {
            Vector2 out1 = direction * half;
            target.LineTo(point + side + out1);
            target.LineTo(other + out1);
        }

        target.LineTo(other);
    }

    /// <summary>Goes from one piece's side to the next one's where they meet at a point.</summary>
    private static void AddJoin(Vector2 point, Vector2 from, Vector2 to, float half, LineJoinType joins, Outline target)
    {
        float cross = Cross(from, to);
        float dot = Vector2.Dot(from, to);
        float square = half * half;
        if (dot > 0 && MathF.Abs(cross) < square * 0.001f)
        {
            target.LineTo(point + to);
            return;
        }

        // On the inside of the corner the sides cross; through the corner itself the line stays whole.
        if (cross < 0)
        {
            target.LineTo(point);
            target.LineTo(point + to);
            return;
        }

        if (joins == LineJoinType.Round)
        {
            float start = MathF.Atan2(from.Y, from.X);
            float sweep = MathF.Atan2(cross, dot);
            target.AddArc(point, new Vector2(half, 0), new Vector2(0, half), start, sweep, point + to);
            return;
        }

        if (joins == LineJoinType.Sharp)
        {
            // The tip lies half a width over the cosine of half the turn away.
            float cosine = MathF.Sqrt(MathF.Max((1 + (dot / square)) / 2, 0));
            if (cosine * SharpLimit >= 1)
            {
                Vector2 middle = Vector2.Normalize(from + to);
                target.LineTo(point + (middle * (half / cosine)));
            }
        }

        target.LineTo(point + to);
    }

    /// <summary>The curve beside a curve, its control where the lines beside the curve's own ends meet.</summary>
    private void AddBeside(in Curve piece, Vector2 startSide, Vector2 endSide, Outline target)
    {
        Vector2 start = piece.Start + startSide;
        Vector2 end = piece.End + endSide;
        if (piece.IsLine)
        {
            target.LineTo(end);
            return;
        }

        Vector2 startDirection = piece.GetStartDirection();
        Vector2 endDirection = piece.GetEndDirection();
        float cross = Cross(startDirection, endDirection);
        float lengths = startDirection.Length() * endDirection.Length();
        if (MathF.Abs(cross) < lengths * 0.0005f)
        {
            target.LineTo(end);
            return;
        }

        float along = Cross(end - start, endDirection) / cross;
        if (along <= 0)
        {
            // Bent tighter than the line is wide, the inner side would turn over and cut a hole. It goes through the line's middle
            // instead, and what it leaves out, two wedges tip to tip where the lines across the bend meet, is added on its own.
            target.LineTo(piece.Start);
            target.LineTo(piece.End);
            target.LineTo(end);
            float turn = Cross(startSide, endSide);
            if (MathF.Abs(turn) > 0)
            {
                Vector2 tip = piece.Start + (startSide * (Cross(piece.End - piece.Start, endSide) / turn));
                AddWedge(piece.Start, piece.End, tip);
                AddWedge(tip, start, end);
            }

            return;
        }

        target.CurveTo(start + (startDirection * along), end);
    }

    /// <summary>Keeps a wedge, turned the way the whole line turns.</summary>
    private void AddWedge(Vector2 first, Vector2 second, Vector2 third)
    {
        if (_wedgeCount + 3 > _wedges.Length)
        {
            Array.Resize(ref _wedges, _wedges.Length * 2);
        }

        bool isTurned = Cross(second - first, third - first) < 0;
        _wedges[_wedgeCount] = first;
        _wedges[_wedgeCount + 1] = isTurned ? third : second;
        _wedges[_wedgeCount + 2] = isTurned ? second : third;
        _wedgeCount += 3;
    }

    private void AddWedges(Outline target)
    {
        for (int i = 0; i < _wedgeCount; i += 3)
        {
            target.MoveTo(_wedges[i]);
            target.LineTo(_wedges[i + 1]);
            target.LineTo(_wedges[i + 2]);
            target.Close();
        }
    }

    private static Curve Reverse(in Curve curve)
    {
        if (curve.IsLine)
        {
            return Curve.Line(curve.End, curve.Start);
        }

        return new Curve(curve.End, curve.Control, curve.Start);
    }

    private Curve GetPiece(int index, bool isBack)
    {
        if (isBack)
        {
            return Reverse(_pieces[_count - 1 - index]);
        }

        return _pieces[index];
    }

    /// <summary>One side of the line along all the pieces, forwards or back, begun with a new contour when it is the first or goes round.</summary>
    private void AddSide(float half, bool isBack, bool isRound, LineJoinType joins, Outline target)
    {
        Curve first = GetPiece(0, isBack);
        Vector2 firstSide = GetSide(first.GetStartDirection(), half);
        Curve piece = first;
        Vector2 side = firstSide;
        if (isRound || !isBack)
        {
            target.MoveTo(first.Start + firstSide);
        }

        for (int i = 0; i < _count; i++)
        {
            Vector2 endSide = GetSide(piece.GetEndDirection(), half);
            AddBeside(piece, side, endSide, target);
            if (i + 1 < _count)
            {
                Curve next = GetPiece(i + 1, isBack);
                Vector2 nextSide = GetSide(next.GetStartDirection(), half);
                AddJoin(piece.End, endSide, nextSide, half, joins, target);
                piece = next;
                side = nextSide;
            }
            else if (isRound)
            {
                AddJoin(piece.End, endSide, firstSide, half, joins, target);
            }
        }
    }

    /// <summary>Keeps a curve that turns little, or its two halves.</summary>
    private void Cut(in Curve curve, int cuts)
    {
        Vector2 start = curve.GetStartDirection();
        Vector2 end = curve.GetEndDirection();
        float startLength = start.Length();
        float endLength = end.Length();
        if (startLength < 0.000001f || endLength < 0.000001f)
        {
            return;
        }

        if (!curve.IsLine && cuts > 0 && Vector2.Dot(start, end) < startLength * endLength * LeastCosine)
        {
            Curve first;
            Curve second;
            curve.Split(0.5f, out first, out second);
            Cut(first, cuts - 1);
            Cut(second, cuts - 1);
            return;
        }

        if (_count == _pieces.Length)
        {
            Array.Resize(ref _pieces, _pieces.Length * 2);
        }

        _pieces[_count] = curve;
        _count++;
    }
}
