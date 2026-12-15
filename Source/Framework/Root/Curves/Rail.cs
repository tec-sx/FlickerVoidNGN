using System;
using System.Numerics;

namespace Straylight.Framework.Curves;

/// <summary>
/// A centripetal Catmull-Rom spline through points (Barry and Goldman's form), which passes through every point and neither loops
/// nor overshoots much at sharp turns, measured by arc length (32 straight pieces a segment) so a place along it moves at an even
/// speed. An open rail holds at its ends; a closed one leads from its last point back to its first and goes round. A camera, a tram
/// or a patrol rides one. Read by many, never changed. Pattern: Value Object.
/// </summary>
public sealed class Rail
{
    /// <summary>How many straight pieces measure each segment between two points.</summary>
    public const int SamplesPerSegment = 32;

    private const float MinKnotInterval = 1e-4f;

    public readonly bool IsClosed;

    private readonly Vector3[] _points;
    private readonly Vector3[] _samples;
    private readonly float[] _distances;
    private readonly int _segments;

    public Rail(ReadOnlySpan<Vector3> points, bool closed)
    {
        if (points.Length == 0)
        {
            throw new ArgumentException("A rail has at least one point.", nameof(points));
        }

        _points = points.ToArray();
        IsClosed = closed && _points.Length > 1;
        _segments = _points.Length - 1;
        if (IsClosed)
        {
            _segments = _points.Length;
        }

        int count = (_segments * SamplesPerSegment) + 1;
        _samples = new Vector3[count];
        _distances = new float[count];
        _samples[0] = _points[0];
        for (int index = 1; index < count; index++)
        {
            int segment = (index - 1) / SamplesPerSegment;
            float t = (float)(index - (segment * SamplesPerSegment)) / SamplesPerSegment;
            _samples[index] = Evaluate(segment, t);
            float step = Vector3.Distance(_samples[index - 1], _samples[index]);
            _distances[index] = _distances[index - 1] + step;
        }
    }

    public int PointCount
    {
        get
        {
            return _points.Length;
        }
    }

    /// <summary>The rail's length from its first point to its last, and back to the first when it is closed.</summary>
    public float Length
    {
        get
        {
            return _distances[_distances.Length - 1];
        }
    }

    public Vector3 GetPointAt(int index)
    {
        return _points[index];
    }

    /// <summary>How far along the rail a point lies.</summary>
    public float GetPointDistance(int index)
    {
        return _distances[index * SamplesPerSegment];
    }

    /// <summary>The place a distance along the rail: held at the ends of an open rail, gone round on a closed one.</summary>
    public Vector3 GetPoint(float distance)
    {
        if (_points.Length == 1)
        {
            return _points[0];
        }

        float along = Fold(distance);
        if (along <= 0)
        {
            return _points[0];
        }

        if (along >= Length)
        {
            return _samples[_samples.Length - 1];
        }

        int sample = FindSample(along);
        float pieceLength = _distances[sample + 1] - _distances[sample];
        float fraction = 0;
        if (pieceLength > 0)
        {
            fraction = (along - _distances[sample]) / pieceLength;
        }

        int segment = sample / SamplesPerSegment;
        float t = (sample - (segment * SamplesPerSegment) + fraction) / SamplesPerSegment;
        return Evaluate(segment, t);
    }

    /// <summary>The way the rail runs a distance along it, one unit long, by the straight piece there; forward (+Z) for a rail of one point.</summary>
    public Vector3 GetDirection(float distance)
    {
        if (Length <= 0)
        {
            return Vector3.UnitZ;
        }

        float along = Fold(distance);
        int sample = FindSample(along);
        Vector3 piece = _samples[sample + 1] - _samples[sample];
        float pieceLength = piece.Length();
        if (pieceLength <= 0)
        {
            return Vector3.UnitZ;
        }

        return piece / pieceLength;
    }

    /// <summary>How far along the rail its place nearest the point lies, over its straight pieces.</summary>
    public float FindNearest(Vector3 point)
    {
        float nearest = 0;
        float nearestSquared = float.MaxValue;
        for (int sample = 0; sample < _samples.Length - 1; sample++)
        {
            Vector3 start = _samples[sample];
            Vector3 piece = _samples[sample + 1] - start;
            float pieceSquared = piece.LengthSquared();
            float along = 0;
            if (pieceSquared > 0)
            {
                float projected = Vector3.Dot(point - start, piece) / pieceSquared;
                along = Math.Clamp(projected, 0, 1);
            }

            Vector3 closest = start + (piece * along);
            float apartSquared = Vector3.DistanceSquared(point, closest);
            if (apartSquared < nearestSquared)
            {
                nearestSquared = apartSquared;
                float pieceLength = _distances[sample + 1] - _distances[sample];
                nearest = _distances[sample] + (pieceLength * along);
            }
        }

        return nearest;
    }

    /// <summary>A distance brought onto the rail: clamped to an open rail, wrapped round a closed one.</summary>
    private float Fold(float distance)
    {
        float length = Length;
        if (!IsClosed || length <= 0)
        {
            return Math.Clamp(distance, 0, length);
        }

        float folded = distance % length;
        if (folded < 0)
        {
            folded += length;
        }

        return folded;
    }

    /// <summary>The last sample at or before the distance, by binary search of the arc lengths.</summary>
    private int FindSample(float distance)
    {
        int low = 0;
        int high = _distances.Length - 2;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (_distances[middle] <= distance)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    /// <summary>Barry and Goldman's pyramid for the centripetal spline between a point and the next, at a parameter from 0 to 1.</summary>
    private Vector3 Evaluate(int segment, float t)
    {
        int count = _points.Length;
        Vector3 p1 = _points[segment];
        Vector3 p2 = _points[(segment + 1) % count];
        Vector3 p0;
        Vector3 p3;
        if (IsClosed)
        {
            p0 = _points[(segment + count - 1) % count];
            p3 = _points[(segment + 2) % count];
        }
        else
        {
            p0 = (2 * p1) - p2;
            if (segment > 0)
            {
                p0 = _points[segment - 1];
            }

            p3 = (2 * p2) - p1;
            if (segment + 2 < count)
            {
                p3 = _points[segment + 2];
            }
        }

        float t0 = 0;
        float t1 = t0 + KnotInterval(p0, p1);
        float t2 = t1 + KnotInterval(p1, p2);
        float t3 = t2 + KnotInterval(p2, p3);
        float time = t1 + ((t2 - t1) * t);
        Vector3 a1 = Mix(p0, p1, t0, t1, time);
        Vector3 a2 = Mix(p1, p2, t1, t2, time);
        Vector3 a3 = Mix(p2, p3, t2, t3, time);
        Vector3 b1 = Mix(a1, a2, t0, t2, time);
        Vector3 b2 = Mix(a2, a3, t1, t3, time);
        return Mix(b1, b2, t1, t2, time);
    }

    private static float KnotInterval(Vector3 from, Vector3 to)
    {
        float distance = Vector3.Distance(from, to);
        return MathF.Max(MathF.Sqrt(distance), MinKnotInterval);
    }

    private static Vector3 Mix(Vector3 from, Vector3 to, float start, float end, float time)
    {
        float weight = (time - start) / (end - start);
        return Vector3.Lerp(from, to, weight);
    }
}
