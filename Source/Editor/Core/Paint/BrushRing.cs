using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// The line on a surface where a brush ends: on each triangle the part of the circle in which the brush's round body cuts it, so the
/// line runs on round corners and over whatever stands out, and lies nowhere but on what is painted.
/// </summary>
public sealed class BrushRing
{
    // A whole circle's lines.
    private const int Segments = 64;

    // What turns this far from the way the brush is held to isn't painted (CoatSurface).
    private const float Away = -0.3f;

    private readonly List<Vector3> _lines = new List<Vector3>();
    private Vector3 _centre;
    private Vector3 _across;
    private Vector3 _along;
    private Vector3 _normal;
    private float _radius;
    private float _depth;

    /// <summary>The lines found since <see cref="Begin"/>, two ends each.</summary>
    public IReadOnlyList<Vector3> Lines
    {
        get { return _lines; }
    }

    /// <summary>The box round the brush; nothing outside it has a line.</summary>
    public Bounds Box { get; private set; }

    /// <summary>Starts anew for a brush held to a normal of length 1, with how far it reaches over the surface and into it, in metres.</summary>
    public void Begin(Vector3 centre, Vector3 normal, float radius, float depth)
    {
        _lines.Clear();
        _centre = centre;
        _normal = normal;
        _radius = radius;
        _depth = depth;
        Vector3 other = MathF.Abs(normal.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        _across = Vector3.Normalize(Vector3.Cross(other, normal));
        _along = Vector3.Cross(normal, _across);
        Vector3 reach = new Vector3(MathF.Max(radius, depth));
        Box = new Bounds(centre - reach, centre + reach);
    }

    /// <summary>Adds the brush's end on a triangle of the world whose front faces so.</summary>
    public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
    {
        if (Vector3.Dot(facing, _normal) < Away)
        {
            return;
        }

        // In the brush's own measure its body is a ball of 1.
        Vector3 brushA = ToBrush(a);
        Vector3 brushB = ToBrush(b);
        Vector3 brushC = ToBrush(c);
        Vector3 across = Vector3.Cross(brushB - brushA, brushC - brushA);
        float length = across.Length();
        if (!(length > 0))
        {
            return;
        }

        Plane circle = new Plane(across / length, 0);
        circle.D = Vector3.Dot(circle.Normal, brushA);
        float radius = MathF.Sqrt(1 - (circle.D * circle.D));
        if (!(radius > 0))
        {
            return;
        }

        Vector3 middle = circle.Normal * circle.D;
        Vector3 first = Vector3.Normalize(brushB - brushA);
        Vector3 second = Vector3.Cross(circle.Normal, first);
        Span<float> angles = stackalloc float[7];
        int count = 0;
        AddCrossings(brushA, brushB, middle, first, second, angles, ref count);
        AddCrossings(brushB, brushC, middle, first, second, angles, ref count);
        AddCrossings(brushC, brushA, middle, first, second, angles, ref count);
        if (count == 0)
        {
            Vector3 somewhere = middle + (first * radius);
            if (IsInside(somewhere, brushA, brushB, brushC, circle.Normal))
            {
                AddArc(middle, first * radius, second * radius, 0, MathF.Tau);
            }

            return;
        }

        Span<float> sorted = angles.Slice(0, count);
        sorted.Sort();
        angles[count] = angles[0] + MathF.Tau;
        for (int index = 0; index < count; index++)
        {
            float half = (angles[index] + angles[index + 1]) / 2;
            Vector3 between = middle + (((first * MathF.Cos(half)) + (second * MathF.Sin(half))) * radius);
            if (IsInside(between, brushA, brushB, brushC, circle.Normal))
            {
                AddArc(middle, first * radius, second * radius, angles[index], angles[index + 1]);
            }
        }
    }

    private Vector3 ToBrush(Vector3 place)
    {
        Vector3 away = place - _centre;
        return new Vector3(Vector3.Dot(away, _across) / _radius, Vector3.Dot(away, _along) / _radius, Vector3.Dot(away, _normal) / _depth);
    }

    private Vector3 ToWorld(Vector3 brush)
    {
        return _centre + (_across * (brush.X * _radius)) + (_along * (brush.Y * _radius)) + (_normal * (brush.Z * _depth));
    }

    // Where an edge goes into the ball or out of it, as angles on the circle.
    private static void AddCrossings(Vector3 from, Vector3 to, Vector3 middle, Vector3 first, Vector3 second, Span<float> angles, ref int count)
    {
        Vector3 way = to - from;
        float a = way.LengthSquared();
        float half = Vector3.Dot(from, way);
        float c = from.LengthSquared() - 1;
        float under = (half * half) - (a * c);
        if (!(under > 0) || !(a > 0))
        {
            return;
        }

        float root = MathF.Sqrt(under);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float share = (-half + (sign * root)) / a;
            if (share >= 0 && share <= 1)
            {
                Vector3 off = from + (way * share) - middle;
                angles[count] = MathF.Atan2(Vector3.Dot(off, second), Vector3.Dot(off, first));
                count++;
            }
        }
    }

    private static bool IsInside(Vector3 place, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
    {
        return IsWithin(place, a, b, normal) && IsWithin(place, b, c, normal) && IsWithin(place, c, a, normal);
    }

    private static bool IsWithin(Vector3 place, Vector3 from, Vector3 to, Vector3 normal)
    {
        Vector3 side = Vector3.Cross(to - from, place - from);
        return Vector3.Dot(side, normal) >= 0;
    }

    private void AddArc(Vector3 middle, Vector3 first, Vector3 second, float from, float to)
    {
        int steps = Math.Max((int)MathF.Ceiling((to - from) / MathF.Tau * Segments), 1);
        Vector3 before = Vector3.Zero;
        for (int step = 0; step <= steps; step++)
        {
            float angle = from + ((to - from) * step / steps);
            Vector3 place = ToWorld(middle + (first * MathF.Cos(angle)) + (second * MathF.Sin(angle)));
            if (step > 0)
            {
                _lines.Add(before);
                _lines.Add(place);
            }

            before = place;
        }
    }
}
