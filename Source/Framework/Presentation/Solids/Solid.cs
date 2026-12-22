using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Framework.Presentation.Solids;

/// <summary>
/// A shape of points and flat faces, what greyboxes, props and buildings are made of: each face lists its points' numbers
/// counter-clockwise seen from outside, as Blender and glTF do, every edge of a closed one is shared by exactly two faces going opposite
/// ways (an open one, as the editor's mesh tools leave it while a hole waits to be filled, has edges with one face), and the faces'
/// corners lie one face after another in one array. It never changes once made; an edit makes another.
/// </summary>
public sealed class Solid
{
    private const int MostOnStack = 128;

    private readonly Vector3[] _points;
    private readonly int[] _corners;
    private readonly int[] _starts;
    private readonly bool _closed;

    private Solid(Vector3[] points, int[] corners, int[] starts, bool closed)
    {
        _points = points;
        _corners = corners;
        _starts = starts;
        _closed = closed;
    }

    /// <summary>Whether every edge has a face on each side, which bodies, paths and shadows need; false for a shape with holes.</summary>
    public bool IsClosed
    {
        get
        {
            return _closed;
        }
    }

    public int PointCount
    {
        get
        {
            return _points.Length;
        }
    }

    public int FaceCount
    {
        get
        {
            return _starts.Length - 1;
        }
    }

    /// <summary>The corners of every face, one face after another.</summary>
    public int CornerCount
    {
        get
        {
            return _corners.Length;
        }
    }

    public ReadOnlySpan<Vector3> Points
    {
        get
        {
            return _points;
        }
    }

    public ReadOnlySpan<int> Corners
    {
        get
        {
            return _corners;
        }
    }

    /// <summary>Whether the other has the same points and faces in the same order.</summary>
    public bool IsSame(Solid other)
    {
        ReadOnlySpan<int> points = MemoryMarshal.Cast<Vector3, int>(_points);
        ReadOnlySpan<int> others = MemoryMarshal.Cast<Vector3, int>(other._points);
        return points.SequenceEqual(others) && _corners.AsSpan().SequenceEqual(other._corners) && _starts.AsSpan().SequenceEqual(other._starts);
    }

    public Vector3 GetPoint(int point)
    {
        return _points[point];
    }

    /// <summary>The points' numbers of the face, counter-clockwise seen from outside.</summary>
    public ReadOnlySpan<int> GetFace(int face)
    {
        int start = _starts[face];
        return new ReadOnlySpan<int>(_corners, start, _starts[face + 1] - start);
    }

    /// <summary>Where the face's corners start among <see cref="Corners"/>.</summary>
    public int GetFaceStart(int face)
    {
        return _starts[face];
    }

    public Bounds GetBounds()
    {
        Bounds bounds = Bounds.Empty;
        for (int i = 0; i < _points.Length; i++)
        {
            bounds = bounds.Include(_points[i]);
        }

        return bounds;
    }

    /// <summary>The face's outward unit normal by Newell's method, which holds for any flat polygon wound counter-clockwise from outside.</summary>
    public Vector3 GetNormal(int face)
    {
        ReadOnlySpan<int> corners = GetFace(face);
        Vector3 sum = Vector3.Zero;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 current = _points[corners[i]];
            int nextCorner = i + 1;
            if (nextCorner == corners.Length)
            {
                nextCorner = 0;
            }

            Vector3 next = _points[corners[nextCorner]];
            sum.X += (current.Y - next.Y) * (current.Z + next.Z);
            sum.Y += (current.Z - next.Z) * (current.X + next.X);
            sum.Z += (current.X - next.X) * (current.Y + next.Y);
        }

        float length = sum.Length();
        if (length < 1e-12f)
        {
            return Vector3.UnitY;
        }

        return sum / length;
    }

    /// <summary>
    /// A solid of the points and faces (<paramref name="sizes"/> says how many corners each face takes of <paramref name="corners"/>,
    /// in order); throws an <see cref="ArgumentException"/> naming what is wrong with one that is open, has a face turned the wrong
    /// way or names a point it lacks.
    /// </summary>
    public static Solid Create(ReadOnlySpan<Vector3> points, ReadOnlySpan<int> corners, ReadOnlySpan<int> sizes)
    {
        Solid? solid;
        string problem;
        if (!TryCreate(points, corners, sizes, out solid, out problem))
        {
            throw new ArgumentException(problem);
        }

        return solid!;
    }

    /// <summary>As <see cref="Create"/>, false with the problem for what is not a closed solid.</summary>
    public static bool TryCreate(ReadOnlySpan<Vector3> points, ReadOnlySpan<int> corners, ReadOnlySpan<int> sizes, out Solid? solid, out string problem)
    {
        return TryMake(points, corners, sizes, false, out solid, out problem);
    }

    /// <summary>
    /// As <see cref="TryCreate"/>, but a shape with holes (edges with a face on one side only, and at least one face) is made too, with
    /// <see cref="IsClosed"/> false: what the editor's mesh tools hold while a deleted face waits to be filled.
    /// </summary>
    public static bool TryCreateOpen(ReadOnlySpan<Vector3> points, ReadOnlySpan<int> corners, ReadOnlySpan<int> sizes, out Solid? solid, out string problem)
    {
        return TryMake(points, corners, sizes, true, out solid, out problem);
    }

    /// <summary>As <see cref="TryCreateOpen"/>, throwing an <see cref="ArgumentException"/> naming what is wrong.</summary>
    public static Solid CreateOpen(ReadOnlySpan<Vector3> points, ReadOnlySpan<int> corners, ReadOnlySpan<int> sizes)
    {
        Solid? solid;
        string problem;
        if (!TryCreateOpen(points, corners, sizes, out solid, out problem))
        {
            throw new ArgumentException(problem);
        }

        return solid!;
    }

    private static bool TryMake(ReadOnlySpan<Vector3> points, ReadOnlySpan<int> corners, ReadOnlySpan<int> sizes, bool open, out Solid? solid, out string problem)
    {
        solid = null;
        int[] starts = new int[sizes.Length + 1];
        int total = 0;
        for (int face = 0; face < sizes.Length; face++)
        {
            starts[face] = total;
            if (sizes[face] < 3)
            {
                problem = "The solid's face " + face + " has " + sizes[face] + " points; a face needs at least three points.";
                return false;
            }

            total += sizes[face];
        }

        starts[sizes.Length] = total;
        if (total != corners.Length)
        {
            problem = "The solid's faces take " + total + " corners, but " + corners.Length + " are given.";
            return false;
        }

        if (open && sizes.Length < 1)
        {
            problem = "The solid has no faces.";
            return false;
        }

        if (!open && sizes.Length < 4)
        {
            problem = "The solid has " + sizes.Length + " faces; a closed solid needs at least four.";
            return false;
        }

        for (int i = 0; i < points.Length; i++)
        {
            Vector3 point = points[i];
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z))
            {
                problem = "The solid's point " + i + " is not a number.";
                return false;
            }
        }

        string? openEdge;
        string? found = FindProblem(points.Length, corners, starts, out openEdge);
        if (found is null && openEdge is not null && !open)
        {
            found = openEdge;
        }

        if (found is not null)
        {
            problem = found;
            return false;
        }

        bool closed = openEdge is null;
        solid = new Solid(points.ToArray(), corners.ToArray(), starts, closed);
        problem = string.Empty;
        return true;
    }

    /// <summary>A box of the size standing on its origin, centred across, as a greybox stands.</summary>
    public static Solid Box(Vector3 size)
    {
        Vector3 half = size / 2;
        Vector3[] points = new Vector3[8];
        for (int i = 0; i < points.Length; i++)
        {
            float x = half.X;
            if ((i & 1) == 0)
            {
                x = -half.X;
            }

            float y = size.Y;
            if ((i & 2) == 0)
            {
                y = 0;
            }

            float z = half.Z;
            if ((i & 4) == 0)
            {
                z = -half.Z;
            }

            points[i] = new Vector3(x, y, z);
        }

        // Each face starts at its bottom left corner seen from outside.
        int[] corners = new int[]
        {
            5, 1, 3, 7,
            0, 4, 6, 2,
            6, 7, 3, 2,
            0, 1, 5, 4,
            4, 5, 7, 6,
            1, 0, 2, 3,
        };
        int[] sizes = new int[] { 4, 4, 4, 4, 4, 4 };
        return Create(points, corners, sizes);
    }

    /// <summary>
    /// A wedge of the size standing on its origin, centred across: full height at the back (-Z), sloping down to the front edge (+Z);
    /// the slope is face 2.
    /// </summary>
    public static Solid Wedge(Vector3 size)
    {
        Vector3 half = size / 2;
        Vector3[] points = new Vector3[]
        {
            new Vector3(-half.X, 0, -half.Z),
            new Vector3(half.X, 0, -half.Z),
            new Vector3(-half.X, size.Y, -half.Z),
            new Vector3(half.X, size.Y, -half.Z),
            new Vector3(-half.X, 0, half.Z),
            new Vector3(half.X, 0, half.Z),
        };
        int[] corners = new int[]
        {
            5, 1, 3,
            0, 4, 2,
            4, 5, 3, 2,
            0, 1, 5, 4,
            1, 0, 2, 3,
        };
        int[] sizes = new int[] { 3, 3, 4, 4, 4 };
        return Create(points, corners, sizes);
    }

    /// <summary>A cylinder of flat sides standing on its origin around the up axis, its points going round counter-clockwise seen from above.</summary>
    public static Solid Cylinder(float radius, float height, int sides)
    {
        if (sides < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(sides), "A cylinder needs at least three sides.");
        }

        Vector3[] points = new Vector3[sides * 2];
        for (int i = 0; i < sides; i++)
        {
            float angle = MathF.Tau * i / sides;
            float x = radius * MathF.Cos(angle);
            float z = -radius * MathF.Sin(angle);
            points[i] = new Vector3(x, 0, z);
            points[sides + i] = new Vector3(x, height, z);
        }

        int[] corners = new int[sides * 4 + sides * 2];
        int[] sizes = new int[sides + 2];
        int at = 0;
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            corners[at] = i;
            corners[at + 1] = next;
            corners[at + 2] = sides + next;
            corners[at + 3] = sides + i;
            at += 4;
            sizes[i] = 4;
        }

        for (int i = 0; i < sides; i++)
        {
            corners[at] = sides + i;
            at++;
        }

        for (int i = sides - 1; i >= 0; i--)
        {
            corners[at] = i;
            at++;
        }

        sizes[sides] = sides;
        sizes[sides + 1] = sides;
        return Create(points, corners, sizes);
    }

    /// <summary>The solid moved, turned, scaled or mirrored; a mirror turns the faces round, so they still face outward.</summary>
    public Solid Transform(in Matrix4x4 matrix)
    {
        Vector3[] points = new Vector3[_points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = Vector3.Transform(_points[i], matrix);
        }

        int[] corners = (int[])_corners.Clone();
        if (matrix.GetDeterminant() < 0)
        {
            for (int face = 0; face < FaceCount; face++)
            {
                int start = _starts[face];
                Array.Reverse(corners, start, _starts[face + 1] - start);
            }
        }

        int[] starts = (int[])_starts.Clone();
        return new Solid(points, corners, starts, _closed);
    }

    // Each edge going one way belongs to one face; one with no face going back along it is named in openEdge.
    private static string? FindProblem(int pointCount, ReadOnlySpan<int> corners, int[] starts, out string? openEdge)
    {
        openEdge = null;
        Span<ulong> ways = stackalloc ulong[MostOnStack];
        if (corners.Length > MostOnStack)
        {
            ways = new ulong[corners.Length];
        }

        ways = ways.Slice(0, corners.Length);
        int faceCount = starts.Length - 1;
        for (int face = 0; face < faceCount; face++)
        {
            int start = starts[face];
            int end = starts[face + 1];
            for (int corner = start; corner < end; corner++)
            {
                int point = corners[corner];
                if ((uint)point >= (uint)pointCount)
                {
                    return "The solid's face " + face + " names point " + point + ", but the solid has " + pointCount + " points.";
                }

                int nextCorner = corner + 1;
                if (nextCorner == end)
                {
                    nextCorner = start;
                }

                int next = corners[nextCorner];
                if (next == point)
                {
                    return "The solid's face " + face + " names point " + point + " twice in a row.";
                }

                // The edge's two points in order, then the way the face runs along it: sorted, the two ways of an edge stand together.
                ulong way = ((ulong)point << 33) | ((ulong)next << 1);
                if (point > next)
                {
                    way = ((ulong)next << 33) | ((ulong)point << 1) | 1;
                }

                ways[corner] = way;
            }
        }

        ways.Sort();
        for (int i = 0; i < ways.Length; i++)
        {
            ulong way = ways[i];
            int from = (int)(way >> 33);
            int to = (int)((way >> 1) & int.MaxValue);
            if ((way & 1) != 0)
            {
                int upper = to;
                to = from;
                from = upper;
            }

            if (i > 0 && ways[i - 1] == way)
            {
                return "The solid has a face turned the wrong way: two faces run from point " + from + " to point " + to + ".";
            }

            ulong back = way ^ 1;
            bool met = i > 0 && ways[i - 1] == back;
            if (!met && i + 1 < ways.Length)
            {
                met = ways[i + 1] == back;
            }

            if (!met && openEdge is null)
            {
                openEdge = "The solid is open: only one face meets the edge from point " + from + " to point " + to + ".";
            }
        }

        return null;
    }
}
