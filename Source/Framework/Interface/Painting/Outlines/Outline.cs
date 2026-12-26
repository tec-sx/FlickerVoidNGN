using System;
using System.Numerics;

namespace Straylight.Framework.Painting.Outlines;

/// <summary>
/// A shape drawn with a pen, as a letter or an icon is: contours of straight lines and curves, y running down. What lies inside is
/// filled, by the rule that a point is inside when the contours turn round it, or, for <see cref="IsEvenOdd"/>, when a line from it
/// crosses them an odd number of times. Kept and filled again, it allocates nothing once it has grown.
/// </summary>
public sealed class Outline
{
    /// <summary>The control points of a circle's eighth lie this far along the tangent, for a radius of one: tan(22.5°).</summary>
    private const float EighthTangent = 0.41421356f;

    private Curve[] _curves = new Curve[32];
    private Contour[] _contours = new Contour[4];
    private int _curveCount;
    private int _contourCount;
    private Vector2 _start;
    private Vector2 _pen;
    private bool _open;

    public bool IsEvenOdd;

    public ReadOnlySpan<Curve> Curves
    {
        get
        {
            return new ReadOnlySpan<Curve>(_curves, 0, _curveCount);
        }
    }

    public ReadOnlySpan<Contour> Contours
    {
        get
        {
            return new ReadOnlySpan<Contour>(_contours, 0, _contourCount);
        }
    }

    /// <summary>Where the pen is.</summary>
    public Vector2 Pen
    {
        get
        {
            return _pen;
        }
    }

    /// <summary>Where the pen came down for this contour, which it goes back to at its end.</summary>
    public Vector2 ContourStart
    {
        get
        {
            return _start;
        }
    }

    public void Clear()
    {
        _curveCount = 0;
        _contourCount = 0;
        _start = Vector2.Zero;
        _pen = Vector2.Zero;
        _open = false;
        IsEvenOdd = false;
    }

    /// <summary>Lifts the pen and puts it down at a point, where the next contour begins.</summary>
    public void MoveTo(Vector2 point)
    {
        _open = false;
        _start = point;
        _pen = point;
    }

    public void LineTo(Vector2 point)
    {
        Curve line = Curve.Line(_pen, point);
        Add(line);
    }

    public void CurveTo(Vector2 control, Vector2 point)
    {
        Curve curve = new Curve(_pen, control, point);
        Add(curve);
    }

    /// <summary>A cubic Bézier curve, cut into as many quadratic ones as keep within the tolerance of it.</summary>
    public void CubicTo(Vector2 control1, Vector2 control2, Vector2 point, float tolerance)
    {
        Vector2 start = _pen;

        // A cubic is furthest from its best quadratic by sqrt(3)/36 of its third difference, and cutting it in n parts divides that by n cubed.
        Vector2 difference = point - (3 * control2) + (3 * control1) - start;
        float error = difference.Length() * 0.0481125f;
        int parts = Math.Clamp((int)MathF.Ceiling(MathF.Cbrt(error / tolerance)), 1, 32);
        Vector2 from = start;
        Vector2 fromTangent = 3 * (control1 - start);
        for (int part = 1; part <= parts; part++)
        {
            float time = (float)part / parts;
            float rest = 1 - time;
            Vector2 to = (start * (rest * rest * rest)) + (control1 * (3 * rest * rest * time)) + (control2 * (3 * rest * time * time)) + (point * (time * time * time));
            if (part == parts)
            {
                to = point;
            }

            Vector2 toTangent = 3 * (((control1 - start) * (rest * rest)) + ((control2 - control1) * (2 * rest * time)) + ((point - control2) * (time * time)));

            // The quadratic through both ends that a part's own cubic comes closest to.
            float third = 1f / (3 * parts);
            Vector2 left = from + (fromTangent * third);
            Vector2 right = to - (toTangent * third);
            Vector2 control = ((3 * (left + right)) - from - to) * 0.25f;
            CurveTo(control, to);
            from = to;
            fromTangent = toTangent;
        }
    }

    /// <summary>
    /// An arc of an ellipse to a point, as SVG's paths describe it: its radii, the ellipse's turn in degrees, whether the longer way
    /// round and whether clockwise as seen on the screen.
    /// </summary>
    public void ArcTo(Vector2 radii, float turn, bool isLong, bool isClockwise, Vector2 point)
    {
        Vector2 start = _pen;
        if (start == point)
        {
            return;
        }

        float radiusX = MathF.Abs(radii.X);
        float radiusY = MathF.Abs(radii.Y);
        if (radiusX == 0 || radiusY == 0)
        {
            LineTo(point);
            return;
        }

        // Turned and squeezed so the ellipse is a circle of radius one; the centre lies on the line between the ends' perpendicular.
        float turned = turn * MathF.PI / 180;
        float sine = MathF.Sin(turned);
        float cosine = MathF.Cos(turned);
        Vector2 half = (start - point) * 0.5f;
        float x = ((cosine * half.X) + (sine * half.Y)) / radiusX;
        float y = ((cosine * half.Y) - (sine * half.X)) / radiusY;
        float squared = (x * x) + (y * y);
        if (squared > 1)
        {
            float grow = MathF.Sqrt(squared);
            radiusX *= grow;
            radiusY *= grow;
            x /= grow;
            y /= grow;
            squared = 1;
        }

        float away = MathF.Sqrt(MathF.Max(1 - squared, 0) / squared);
        if (isLong == isClockwise)
        {
            away = -away;
        }

        float centreX = away * y;
        float centreY = -away * x;
        float from = MathF.Atan2(y - centreY, x - centreX);
        float to = MathF.Atan2(-y - centreY, -x - centreX);
        float sweep = to - from;
        if (isClockwise && sweep < 0)
        {
            sweep += 2 * MathF.PI;
        }
        else if (!isClockwise && sweep > 0)
        {
            sweep -= 2 * MathF.PI;
        }

        Vector2 axisX = new Vector2(cosine * radiusX, sine * radiusX);
        Vector2 axisY = new Vector2(-sine * radiusY, cosine * radiusY);
        Vector2 centre = ((start + point) * 0.5f) + (axisX * centreX) + (axisY * centreY);
        AddArc(centre, axisX, axisY, from, sweep, point);
    }

    /// <summary>Draws back to where the contour began and lifts the pen there.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        if (_pen != _start)
        {
            LineTo(_start);
        }

        _contours[_contourCount - 1].IsClosed = true;
        _open = false;
    }

    /// <summary>The smallest and largest corner of all the curves' points, which hold them; both zero for an outline of nothing.</summary>
    public void GetBounds(out Vector2 least, out Vector2 most)
    {
        if (_curveCount == 0)
        {
            least = Vector2.Zero;
            most = Vector2.Zero;
            return;
        }

        least = new Vector2(float.MaxValue);
        most = new Vector2(float.MinValue);
        for (int i = 0; i < _curveCount; i++)
        {
            ref Curve curve = ref _curves[i];
            least = Vector2.Min(least, Vector2.Min(curve.Start, Vector2.Min(curve.Control, curve.End)));
            most = Vector2.Max(most, Vector2.Max(curve.Start, Vector2.Max(curve.Control, curve.End)));
        }
    }

    /// <summary>
    /// An arc round a centre, its two axes from the centre to the ellipse's edge, from an angle by a sweep, in curves of an eighth of a
    /// turn at most, ending at a point given, as the sum of angles is never quite there.
    /// </summary>
    internal void AddArc(Vector2 centre, Vector2 axisX, Vector2 axisY, float from, float sweep, Vector2 end)
    {
        int parts = Math.Max((int)MathF.Ceiling((MathF.Abs(sweep) / (MathF.PI / 4)) - 0.001f), 1);
        float step = sweep / parts;
        float tangent = EighthTangent;
        if (MathF.Abs(step) < (MathF.PI / 4) - 0.0001f)
        {
            tangent = MathF.Tan(MathF.Abs(step) / 2);
        }

        if (sweep < 0)
        {
            tangent = -tangent;
        }

        for (int part = 1; part <= parts; part++)
        {
            float angle = from + (step * (part - 1));
            float sine = MathF.Sin(angle);
            float cosine = MathF.Cos(angle);
            Vector2 control = centre + (axisX * (cosine - (sine * tangent))) + (axisY * (sine + (cosine * tangent)));
            Vector2 to = end;
            if (part < parts)
            {
                float next = from + (step * part);
                to = centre + (axisX * MathF.Cos(next)) + (axisY * MathF.Sin(next));
            }

            CurveTo(control, to);
        }
    }

    private void Add(in Curve curve)
    {
        if (!_open)
        {
            if (_contourCount == _contours.Length)
            {
                Array.Resize(ref _contours, _contours.Length * 2);
            }

            Contour contour = default;
            contour.First = _curveCount;
            _contours[_contourCount] = contour;
            _contourCount++;
            _start = _pen;
            _open = true;
        }

        if (_curveCount == _curves.Length)
        {
            Array.Resize(ref _curves, _curves.Length * 2);
        }

        _curves[_curveCount] = curve;
        _curveCount++;
        _contours[_contourCount - 1].Count++;
        _pen = curve.End;
    }
}
