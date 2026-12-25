using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Props.Making;

/// <summary>
/// The shapes props are made of beside plain boxes: a box with its edges cut, a thing turned on a lathe, full or hollow, and a shard of
/// a hollow one. All stand on their origin, centred across.
/// </summary>
internal sealed class PropShapes
{
    private readonly List<Vector3> _points = new List<Vector3>();
    private readonly List<int> _corners = new List<int>();
    private readonly List<int> _sizes = new List<int>();

    /// <summary>A box of the size, its edges cut off by so much.</summary>
    public Solid MakeBox(Vector3 size, float bevel)
    {
        float most = 0.45f * MathF.Min(size.X, MathF.Min(size.Y, size.Z));
        bevel = MathF.Min(bevel, most);
        if (bevel <= 0)
        {
            return Solid.Box(size);
        }

        Begin();
        Vector3 half = size / 2;
        Vector3 middle = new Vector3(0, half.Y, 0);
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 way = GetWay(corner);
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 point = half - new Vector3(bevel);
                point[axis] = half[axis];
                _points.Add(middle + (point * way));
            }
        }

        Span<int> face = stackalloc int[4];
        for (int axis = 0; axis < 3; axis++)
        {
            int across = 1 << ((axis + 1) % 3);
            int along = 1 << ((axis + 2) % 3);
            for (int side = 0; side < 2; side++)
            {
                int first = side << axis;
                face[0] = Number(first, axis);
                face[1] = Number(first | across, axis);
                face[2] = Number(first | across | along, axis);
                face[3] = Number(first | along, axis);
                AddFace(face, middle);
            }

            int other = (axis + 1) % 3;
            int third = (axis + 2) % 3;
            for (int edge = 0; edge < 4; edge++)
            {
                int first = ((edge & 1) << axis) | ((edge >> 1) << other);
                int last = first | (1 << third);
                face[0] = Number(first, axis);
                face[1] = Number(first, other);
                face[2] = Number(last, other);
                face[3] = Number(last, axis);
                AddFace(face, middle);
            }
        }

        for (int corner = 0; corner < 8; corner++)
        {
            face[0] = Number(corner, 0);
            face[1] = Number(corner, 1);
            face[2] = Number(corner, 2);
            AddFace(face.Slice(0, 3), middle);
        }

        return End();
    }

    /// <summary>The outline, each a radius and a height from its foot up, turned round the up axis; with a wall it is hollow and open at its top.</summary>
    public Solid MakeLathe(Vector2[] outline, int sides, float wall)
    {
        Begin();
        int rings = outline.Length;
        if (wall > 0)
        {
            rings *= 2;
        }

        for (int ring = 0; ring < rings; ring++)
        {
            Vector2 at;
            if (ring < outline.Length)
            {
                at = outline[ring];
            }
            else
            {
                at = GetInner(outline, rings - 1 - ring, wall);
            }

            for (int side = 0; side < sides; side++)
            {
                _points.Add(Turn(at, side, sides));
            }
        }

        for (int ring = 0; ring + 1 < rings; ring++)
        {
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                _corners.Add((ring * sides) + side);
                _corners.Add((ring * sides) + next);
                _corners.Add(((ring + 1) * sides) + next);
                _corners.Add(((ring + 1) * sides) + side);
                _sizes.Add(4);
            }
        }

        for (int side = sides - 1; side >= 0; side--)
        {
            _corners.Add(side);
        }

        for (int side = 0; side < sides; side++)
        {
            _corners.Add(((rings - 1) * sides) + side);
        }

        _sizes.Add(sides);
        _sizes.Add(sides);
        return End();
    }

    /// <summary>A shard of a hollow turned part's wall: so many of its sides on from one, between two rings of its outline.</summary>
    public Solid MakeShard(Vector2[] outline, int sides, float wall, int fromSide, int sideCount, int fromRing, int toRing)
    {
        Begin();
        int rings = toRing - fromRing + 1;
        int columns = sideCount + 1;
        for (int layer = 0; layer < 2; layer++)
        {
            for (int ring = 0; ring < rings; ring++)
            {
                Vector2 at = outline[fromRing + ring];
                if (layer == 1)
                {
                    at = GetInner(outline, fromRing + ring, wall);
                }

                for (int column = 0; column < columns; column++)
                {
                    _points.Add(Turn(at, fromSide + column, sides));
                }
            }
        }

        int inside = rings * columns;
        for (int ring = 0; ring + 1 < rings; ring++)
        {
            for (int column = 0; column + 1 < columns; column++)
            {
                int first = (ring * columns) + column;
                AddQuad(first, first + 1, first + columns + 1, first + columns);
                AddQuad(inside + first, inside + first + columns, inside + first + columns + 1, inside + first + 1);
            }

            int low = ring * columns;
            int last = low + columns - 1;
            AddQuad(low, low + columns, inside + low + columns, inside + low);
            AddQuad(last, inside + last, inside + last + columns, last + columns);
        }

        int top = (rings - 1) * columns;
        for (int column = 0; column + 1 < columns; column++)
        {
            AddQuad(column + 1, column, inside + column, inside + column + 1);
            AddQuad(top + column, top + column + 1, inside + top + column + 1, inside + top + column);
        }

        return End();
    }

    /// <summary>The volume and the area of a closed solid, by its faces.</summary>
    public static void Measure(Solid solid, out float volume, out float area, out Vector3 middle)
    {
        volume = 0;
        area = 0;
        Vector3 moment = Vector3.Zero;
        for (int face = 0; face < solid.FaceCount; face++)
        {
            ReadOnlySpan<int> corners = solid.GetFace(face);
            Vector3 first = solid.GetPoint(corners[0]);
            for (int i = 1; i + 1 < corners.Length; i++)
            {
                Vector3 second = solid.GetPoint(corners[i]);
                Vector3 third = solid.GetPoint(corners[i + 1]);
                float part = Vector3.Dot(first, Vector3.Cross(second, third)) / 6;
                volume += part;
                moment += part * (first + second + third) / 4;
                area += Vector3.Cross(second - first, third - first).Length() / 2;
            }
        }

        middle = solid.GetBounds().Center;
        if (volume > 1e-9f)
        {
            middle = moment / volume;
        }
    }

    // The wall's inner side: its floor is as thick as the wall.
    private static Vector2 GetInner(Vector2[] outline, int ring, float wall)
    {
        Vector2 at = outline[ring];
        return new Vector2(MathF.Max(at.X - wall, 0.0005f), MathF.Max(at.Y, outline[0].Y + wall));
    }

    // Counter-clockwise seen from above, as a solid's cylinder goes.
    private static Vector3 Turn(Vector2 at, int side, int sides)
    {
        float angle = MathF.Tau * side / sides;
        return new Vector3(at.X * MathF.Cos(angle), at.Y, -at.X * MathF.Sin(angle));
    }

    private static Vector3 GetWay(int corner)
    {
        Vector3 way = -Vector3.One;
        for (int axis = 0; axis < 3; axis++)
        {
            if ((corner & (1 << axis)) != 0)
            {
                way[axis] = 1;
            }
        }

        return way;
    }

    private static int Number(int corner, int axis)
    {
        return (corner * 3) + axis;
    }

    private void Begin()
    {
        _points.Clear();
        _corners.Clear();
        _sizes.Clear();
    }

    private Solid End()
    {
        Vector3[] points = _points.ToArray();
        int[] corners = _corners.ToArray();
        int[] sizes = _sizes.ToArray();
        return Solid.Create(points, corners, sizes);
    }

    private void AddQuad(int a, int b, int c, int d)
    {
        _corners.Add(a);
        _corners.Add(b);
        _corners.Add(c);
        _corners.Add(d);
        _sizes.Add(4);
    }

    // A face of a convex shape, turned so that it looks away from the shape's middle.
    private void AddFace(ReadOnlySpan<int> face, Vector3 middle)
    {
        Vector3 first = _points[face[0]];
        Vector3 normal = Vector3.Cross(_points[face[1]] - first, _points[face[2]] - first);
        bool turned = Vector3.Dot(normal, first - middle) < 0;
        for (int i = 0; i < face.Length; i++)
        {
            int corner = i;
            if (turned)
            {
                corner = face.Length - 1 - i;
            }

            _corners.Add(face[corner]);
        }

        _sizes.Add(face.Length);
    }
}
