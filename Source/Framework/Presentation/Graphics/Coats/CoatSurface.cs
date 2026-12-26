using System;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Framework.Graphics.Coats;

/// <summary>The triangles that wear a coat, in the coat's cells: they tell a brush which bricks the surface passes through where it touches it.</summary>
public sealed class CoatSurface
{
    // A surface that faces two sides as good as alike is painted on both, as the last bit of its normal picks the one it is drawn from.
    private const float Tie = 0.001f;

    // What turns this far away from the way the brush is held to (the cosine between them) isn't touched, as a thin wall's other face.
    private const float Away = -0.3f;

    // The corners of a cell lie up to so many cells off the surface in it, so what touches them reaches that much farther.
    private const float Room = 2;

    // Room for the last bits of a place that lies on the border of two bricks.
    private const float Margin = 0.02f;

    // The bricks a key can name end at 2,048 cells from the thing's origin; those at the very end have no neighbours to share with.
    private const float Farthest = 2040;

    // Triangles that follow one another in a mesh lie near one another: so many are passed over at once.
    private const int BlockSize = 64;

    private readonly CoatReach _reach = new CoatReach();
    private Triangle[] _triangles = Array.Empty<Triangle>();
    private Bounds[] _boxes = Array.Empty<Bounds>();
    private Bounds[] _blocks = Array.Empty<Bounds>();
    private int _count;

    // The bricks found last.
    private uint[] _keys = new uint[64];
    private int _found;

    public int Count
    {
        get { return _count; }
    }

    /// <summary>How the stamp asked about last gets to the corners.</summary>
    internal CoatReach StampReach
    {
        get { return _reach; }
    }

    public void Clear()
    {
        _count = 0;
    }

    /// <summary>Takes a mesh's triangles, three indices each, with what turns their space into the coat's cells (<see cref="Coat.GetWorldToCells"/>).</summary>
    public void Add(ReadOnlySpan<Vector3> positions, ReadOnlySpan<VertexAttributes> attributes, ReadOnlySpan<uint> indices, in Matrix4x4 toCells)
    {
        int needed = _count + (indices.Length / 3);
        if (needed > _triangles.Length)
        {
            int capacity = Math.Max(needed, _triangles.Length * 2);
            Array.Resize(ref _triangles, capacity);
            Array.Resize(ref _boxes, capacity);
            Array.Resize(ref _blocks, (capacity / BlockSize) + 1);
        }

        Matrix4x4 back;
        Matrix4x4.Invert(toCells, out back);
        Matrix4x4 turn = Matrix4x4.Transpose(back);
        for (int index = 0; index + 2 < indices.Length; index += 3)
        {
            int first = (int)indices[index];
            int second = (int)indices[index + 1];
            int third = (int)indices[index + 2];
            Triangle triangle = new Triangle();
            triangle.A = Vector3.Transform(positions[first], toCells);
            triangle.B = Vector3.Transform(positions[second], toCells);
            triangle.C = Vector3.Transform(positions[third], toCells);
            Vector3 normalA = Vector3.TransformNormal(attributes[first].Normal, turn);
            Vector3 normalB = Vector3.TransformNormal(attributes[second].Normal, turn);
            Vector3 normalC = Vector3.TransformNormal(attributes[third].Normal, turn);
            Vector3 normal = Vector3.Cross(triangle.B - triangle.A, triangle.C - triangle.A);
            float length = normal.Length();
            if (!(length > 0) || !float.IsFinite(length))
            {
                continue;
            }

            // Its front is where its corners' normals point, however it is wound.
            if (Vector3.Dot(normal, normalA + normalB + normalC) < 0)
            {
                length = -length;
            }

            triangle.Normal = normal / length;
            triangle.Sides = FindSides(normalA, normalB, normalC);
            _triangles[_count] = triangle;
            Vector3 min = Vector3.Min(Vector3.Min(triangle.A, triangle.B), triangle.C);
            Vector3 max = Vector3.Max(Vector3.Max(triangle.A, triangle.B), triangle.C);
            Bounds box = new Bounds(min, max);
            _boxes[_count] = box;
            int block = _count / BlockSize;
            Bounds others = _count % BlockSize == 0 ? Bounds.Empty : _blocks[block];
            _blocks[block] = others.Include(in box);
            _count++;
        }
    }

    /// <summary>The keys of the bricks the surface passes through within a stamp's reach, each once, until the next call.</summary>
    internal ReadOnlySpan<uint> FindBricks(in CoatStamp stamp)
    {
        _found = 0;
        Vector3 range = new Vector3(CoatReach.GetRange(stamp.Radius));
        Vector3 farthest = new Vector3(Farthest);
        Vector3 min = Vector3.Max(stamp.Centre - range, -farthest);
        Vector3 max = Vector3.Min(stamp.Centre + range, farthest);
        Bounds touched = new Bounds(min, max);
        _reach.Begin(stamp.Centre, stamp.Normal, stamp.Radius);
        for (int first = 0; first < _count; first += BlockSize)
        {
            if (!_blocks[first / BlockSize].Intersects(in touched))
            {
                continue;
            }

            int end = Math.Min(first + BlockSize, _count);
            for (int index = first; index < end; index++)
            {
                if (_boxes[index].Intersects(in touched))
                {
                    _reach.Add(in _triangles[index].A, in _triangles[index].B, in _triangles[index].C);
                    FindBricks(index, in touched, in stamp);
                }
            }
        }

        _reach.Finish();
        return new ReadOnlySpan<uint>(_keys, 0, _found);
    }

    private void FindBricks(int index, in Bounds touched, in CoatStamp stamp)
    {
        ref readonly Triangle triangle = ref _triangles[index];
        if (Vector3.Dot(triangle.Normal, stamp.Normal) < Away)
        {
            return;
        }

        Vector3 min = Vector3.Max(_boxes[index].Min, touched.Min);
        Vector3 max = Vector3.Min(_boxes[index].Max, touched.Max);
        for (int side = 0; side < Coat.Sides; side++)
        {
            if ((triangle.Sides & (1 << side)) != 0)
            {
                FindBricks(in triangle, side, min, max, in stamp);
            }
        }
    }

    // The sides a triangle may be drawn from: the axis its normal has most of, for every normal between those of its corners. A side
    // is none of them when another axis has more of it at all three corners, as it then has between them too.
    private static int FindSides(Vector3 normalA, Vector3 normalB, Vector3 normalC)
    {
        int sides = 0;
        for (int side = 0; side < Coat.Sides; side++)
        {
            int axis = side >> 1;
            float sign = (side & 1) == 0 ? 1 : -1;
            bool faces = true;
            for (int other = 0; other < 3; other++)
            {
                if (other == axis)
                {
                    continue;
                }

                float a = normalA[axis] * sign;
                float b = normalB[axis] * sign;
                float c = normalC[axis] * sign;
                float over = MathF.Max(MathF.Max(a - normalA[other], b - normalB[other]), c - normalC[other]);
                float under = MathF.Max(MathF.Max(a + normalA[other], b + normalB[other]), c + normalC[other]);
                faces = faces && over >= -Tie && under >= -Tie;
            }

            if (faces)
            {
                sides |= 1 << side;
            }
        }

        return sides;
    }

    // The bricks of one side that a triangle passes through within a box of cells.
    private void FindBricks(in Triangle triangle, int side, Vector3 min, Vector3 max, in CoatStamp stamp)
    {
        Vector3 a = Coat.Turn(side, triangle.A);
        Vector3 b = Coat.Turn(side, triangle.B);
        Vector3 c = Coat.Turn(side, triangle.C);
        Vector3 normal = Coat.Turn(side, triangle.Normal);
        Vector3 centre = Coat.Turn(side, stamp.Centre);
        Vector3 margin = new Vector3(Margin);
        Vector3 size = new Vector3(Coat.CellsAcross, Coat.CellsAcross, Coat.CellsDeep);
        Vector3 half = size / 2;
        Vector3 first = (Coat.Turn(side, min) - margin) / size;
        Vector3 last = (Coat.Turn(side, max) + margin) / size;
        int lastDeep = (int)MathF.Floor(last.Z);
        int lastUp = (int)MathF.Floor(last.Y);
        int lastAcross = (int)MathF.Floor(last.X);
        float thick = Vector3.Dot(Vector3.Abs(normal), half) + Margin;
        float reach = stamp.Radius + Room;
        for (int deep = (int)MathF.Floor(first.Z); deep <= lastDeep; deep++)
        {
            for (int up = (int)MathF.Floor(first.Y); up <= lastUp; up++)
            {
                for (int across = (int)MathF.Floor(first.X); across <= lastAcross; across++)
                {
                    Vector3 middle = (new Vector3(across, up, deep) * size) + half;
                    Vector3 away = Vector3.Max(Vector3.Abs(middle - centre) - half, Vector3.Zero);
                    float off = Vector3.Dot(normal, middle - a);
                    if (away.LengthSquared() > reach * reach || MathF.Abs(off) > thick)
                    {
                        continue;
                    }

                    if (IsBeside(a, b, c, middle, half) || IsBeside(b, c, a, middle, half) || IsBeside(c, a, b, middle, half))
                    {
                        continue;
                    }

                    uint key = Coat.KeyOf(side, across, up, deep);
                    Include(key);
                }
            }
        }
    }

    // Whether a brick lies wholly beyond one edge of a triangle, looked at along the side's own way.
    private static bool IsBeside(Vector3 start, Vector3 end, Vector3 opposite, Vector3 middle, Vector3 half)
    {
        Vector2 beyond = new Vector2(end.Y - start.Y, start.X - end.X);
        float inside = (beyond.X * (opposite.X - start.X)) + (beyond.Y * (opposite.Y - start.Y));
        if (inside > 0)
        {
            beyond = -beyond;
        }

        float past = (beyond.X * (middle.X - start.X)) + (beyond.Y * (middle.Y - start.Y));
        float room = (MathF.Abs(beyond.X) * (half.X + Margin)) + (MathF.Abs(beyond.Y) * (half.Y + Margin));
        return past > room;
    }

    private void Include(uint key)
    {
        ReadOnlySpan<uint> found = new ReadOnlySpan<uint>(_keys, 0, _found);
        if (found.Contains(key))
        {
            return;
        }

        if (_found == _keys.Length)
        {
            Array.Resize(ref _keys, _found * 2);
        }

        _keys[_found] = key;
        _found++;
    }

    private struct Triangle
    {
        public Vector3 A;
        public Vector3 B;
        public Vector3 C;

        /// <summary>The way it faces, of length 1.</summary>
        public Vector3 Normal;

        /// <summary>A bit for each side it is painted from.</summary>
        public int Sides;
    }
}
