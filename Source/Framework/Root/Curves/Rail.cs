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

    // Each straight piece from a sample to the next, an axis an array so the search reads a vector of pieces at once: where it
    // starts, the way to its end, and one over its length squared (0 for a piece of no length).
    private readonly float[] _startXs;
    private readonly float[] _startYs;
    private readonly float[] _startZs;
    private readonly float[] _wayXs;
    private readonly float[] _wayYs;
    private readonly float[] _wayZs;
    private readonly float[] _inverseSquares;

    // A ball round each segment's samples, so the search for the nearest place skips the segments too far to hold it.
    private readonly Vector3[] _ballCenters;
    private readonly float[] _ballRadii;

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

        int pieces = count - 1;
        _startXs = new float[pieces];
        _startYs = new float[pieces];
        _startZs = new float[pieces];
        _wayXs = new float[pieces];
        _wayYs = new float[pieces];
        _wayZs = new float[pieces];
        _inverseSquares = new float[pieces];
        for (int piece = 0; piece < pieces; piece++)
        {
            Vector3 start = _samples[piece];
            Vector3 way = _samples[piece + 1] - start;
            float squared = way.LengthSquared();
            _startXs[piece] = start.X;
            _startYs[piece] = start.Y;
            _startZs[piece] = start.Z;
            _wayXs[piece] = way.X;
            _wayYs[piece] = way.Y;
            _wayZs[piece] = way.Z;
            if (squared > 0)
            {
                _inverseSquares[piece] = 1 / squared;
            }
        }

        _ballCenters = new Vector3[_segments];
        _ballRadii = new float[_segments];
        for (int segment = 0; segment < _segments; segment++)
        {
            int first = segment * SamplesPerSegment;
            Vector3 low = _samples[first];
            Vector3 high = low;
            for (int sample = first + 1; sample <= first + SamplesPerSegment; sample++)
            {
                low = Vector3.Min(low, _samples[sample]);
                high = Vector3.Max(high, _samples[sample]);
            }

            Vector3 center = (low + high) * 0.5f;
            float radius = 0;
            for (int sample = first; sample <= first + SamplesPerSegment; sample++)
            {
                float apart = Vector3.Distance(center, _samples[sample]);
                radius = MathF.Max(radius, apart);
            }

            _ballCenters[segment] = center;
            _ballRadii[segment] = radius;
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

    /// <summary>
    /// The part of the way from a point to the next at a distance along the rail; <paramref name="point"/>, 0 at first, is moved on to
    /// the point before the distance, so a walk down the rail looks at each once.
    /// </summary>
    public float GetShare(float distance, ref int point)
    {
        while (point < _segments - 1 && GetPointDistance(point + 1) < distance)
        {
            point++;
        }

        float from = GetPointDistance(point);
        float apart = GetPointDistance(point + 1) - from;
        if (apart <= 0)
        {
            return 0;
        }

        return Math.Clamp((distance - from) / apart, 0, 1);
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

    /// <summary>
    /// How far along the rail its place nearest the point lies, over its straight pieces. The segment whose ball's centre is nearest
    /// is searched first; then only the segments whose balls reach nearer than the place found so far.
    /// </summary>
    public float FindNearest(Vector3 point)
    {
        if (_segments == 0)
        {
            return 0;
        }

        int first = 0;
        float firstSquared = float.MaxValue;
        for (int segment = 0; segment < _segments; segment++)
        {
            float squared = Vector3.DistanceSquared(point, _ballCenters[segment]);
            if (squared < firstSquared)
            {
                firstSquared = squared;
                first = segment;
            }
        }

        float nearest = 0;
        float nearestSquared = float.MaxValue;
        SearchSegment(first, point, ref nearest, ref nearestSquared);
        float reach = MathF.Sqrt(nearestSquared);
        for (int segment = 0; segment < _segments; segment++)
        {
            float limit = _ballRadii[segment] + reach;
            float squared = Vector3.DistanceSquared(point, _ballCenters[segment]);
            if (segment == first || squared >= limit * limit)
            {
                continue;
            }

            SearchSegment(segment, point, ref nearest, ref nearestSquared);
            reach = MathF.Sqrt(nearestSquared);
        }

        return nearest;
    }

    // The pieces of a segment a vector of them at a time (32 is a whole number of vectors on every machine), each lane keeping the
    // nearest of its pieces, then the lanes compared.
    private void SearchSegment(int segment, Vector3 point, ref float nearest, ref float nearestSquared)
    {
        int lanes = Vector<float>.Count;
        Vector<float> pointX = new Vector<float>(point.X);
        Vector<float> pointY = new Vector<float>(point.Y);
        Vector<float> pointZ = new Vector<float>(point.Z);
        Vector<float> zero = Vector<float>.Zero;
        Vector<float> one = Vector<float>.One;
        Vector<float> bestSquares = new Vector<float>(float.MaxValue);
        Vector<float> bestAlongs = zero;
        Vector<int> bestPieces = Vector<int>.Zero;
        int start = segment * SamplesPerSegment;
        int end = start + SamplesPerSegment;
        for (int piece = start; piece < end; piece += lanes)
        {
            Vector<float> startX = new Vector<float>(_startXs, piece);
            Vector<float> startY = new Vector<float>(_startYs, piece);
            Vector<float> startZ = new Vector<float>(_startZs, piece);
            Vector<float> wayX = new Vector<float>(_wayXs, piece);
            Vector<float> wayY = new Vector<float>(_wayYs, piece);
            Vector<float> wayZ = new Vector<float>(_wayZs, piece);
            Vector<float> inverse = new Vector<float>(_inverseSquares, piece);
            Vector<float> projected = (((pointX - startX) * wayX) + ((pointY - startY) * wayY) + ((pointZ - startZ) * wayZ)) * inverse;
            Vector<float> along = Vector.Min(Vector.Max(projected, zero), one);
            Vector<float> apartX = startX + (wayX * along) - pointX;
            Vector<float> apartY = startY + (wayY * along) - pointY;
            Vector<float> apartZ = startZ + (wayZ * along) - pointZ;
            Vector<float> squares = (apartX * apartX) + (apartY * apartY) + (apartZ * apartZ);
            Vector<int> closer = Vector.LessThan(squares, bestSquares);
            Vector<int> pieces = Vector<int>.Indices + new Vector<int>(piece);
            bestSquares = Vector.ConditionalSelect(closer, squares, bestSquares);
            bestAlongs = Vector.ConditionalSelect(closer, along, bestAlongs);
            bestPieces = Vector.ConditionalSelect(closer, pieces, bestPieces);
        }

        for (int lane = 0; lane < lanes; lane++)
        {
            float squared = bestSquares[lane];
            if (squared < nearestSquared)
            {
                int piece = bestPieces[lane];
                float pieceLength = _distances[piece + 1] - _distances[piece];
                nearestSquared = squared;
                nearest = _distances[piece] + (pieceLength * bestAlongs[lane]);
            }
        }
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
