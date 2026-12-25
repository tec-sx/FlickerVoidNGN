using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Props.Making;

/// <summary>
/// Cuts a prop's parts into what they break into, the same on every run for one seed: a full part into the cells round some points in
/// it (each cell is the part cut by the planes halfway to the other points), a hollow turned one into shards of its wall.
/// </summary>
internal sealed class PieceCutter
{
    // A cell smaller than this share of its part, or thinner than this, is dust.
    private const float LeastShare = 1e-3f;
    private const float LeastSize = 0.004f;
    private const int Tries = 8;

    private readonly PropShapes _shapes = new PropShapes();
    private readonly List<Vector3> _points = new List<Vector3>();
    private readonly List<int> _corners = new List<int>();
    private readonly List<int> _sizes = new List<int>();
    private readonly List<int> _rim = new List<int>();
    private float[] _distances = new float[64];
    private int[] _kept = new int[64];
    private uint _state;

    public void Start(int seed)
    {
        _state = (uint)seed * 2654435761u;
        if (_state == 0)
        {
            _state = 1;
        }
    }

    /// <summary>Adds the pieces of the part, in the prop's space; one of a hollow turned part is as many as the file says, one of any other as many as <paramref name="count"/>.</summary>
    public void Cut(in PropPart part, PropBreak how, int count, List<Solid> pieces)
    {
        if (part.Lathe.Length > 0 && part.Wall > 0)
        {
            CutShell(in part, how, pieces);
            return;
        }

        Solid whole = part.Shape.Transform(in part.Place);
        CutCells(whole, count, pieces);
    }

    /// <summary>What of a solid of no hollows lies behind the plane; null for nothing, or no more than dust.</summary>
    public Solid? Clip(Solid solid, Vector3 point, Vector3 normal)
    {
        Bounds bounds = solid.GetBounds();
        float near = 1e-5f * bounds.Extents.Length();
        int count = solid.PointCount;
        if (_distances.Length < count)
        {
            _distances = new float[count * 2];
            _kept = new int[count * 2];
        }

        bool isCut = false;
        bool isKept = false;
        _points.Clear();
        _corners.Clear();
        _sizes.Clear();
        _rim.Clear();
        for (int i = 0; i < count; i++)
        {
            float distance = Vector3.Dot(solid.GetPoint(i) - point, normal);
            if (MathF.Abs(distance) < near)
            {
                distance = 0;
            }

            _distances[i] = distance;
            isCut |= distance > 0;
            isKept |= distance < 0;
            _kept[i] = -1;
            if (distance <= 0)
            {
                _kept[i] = _points.Count;
                _points.Add(solid.GetPoint(i));
            }
        }

        if (!isKept)
        {
            return null;
        }

        if (!isCut)
        {
            return solid;
        }

        for (int face = 0; face < solid.FaceCount; face++)
        {
            ClipFace(solid, face, near);
        }

        AddCap(normal);
        Solid? made;
        string problem;
        Vector3[] points = _points.ToArray();
        int[] corners = _corners.ToArray();
        int[] sizes = _sizes.ToArray();
        if (!Solid.TryCreate(points, corners, sizes, out made, out problem))
        {
            return null;
        }

        return made;
    }

    private void CutCells(Solid whole, int count, List<Solid> pieces)
    {
        Bounds bounds = whole.GetBounds();
        Vector3 middle = bounds.Center;
        Vector3 half = bounds.Extents;
        float apart = 0.15f * MathF.Max(half.X, MathF.Max(half.Y, half.Z));
        Span<Vector3> seeds = stackalloc Vector3[count];
        for (int i = 0; i < count; i++)
        {
            for (int attempt = 0; attempt < Tries; attempt++)
            {
                Vector3 at = new Vector3(Next(), Next(), Next());
                seeds[i] = middle + (((2 * at) - Vector3.One) * half * 0.85f);
                if (IsApart(seeds.Slice(0, i), seeds[i], apart))
                {
                    break;
                }
            }
        }

        float volume;
        float area;
        Vector3 centre;
        PropShapes.Measure(whole, out volume, out area, out centre);
        for (int i = 0; i < count; i++)
        {
            Solid? cell = whole;
            for (int other = 0; other < count && cell is not null; other++)
            {
                if (other == i || seeds[other] == seeds[i])
                {
                    continue;
                }

                Vector3 halfway = (seeds[i] + seeds[other]) / 2;
                Vector3 toward = Vector3.Normalize(seeds[other] - seeds[i]);
                cell = Clip(cell, halfway, toward);
            }

            if (cell is not null && IsThing(cell, volume))
            {
                pieces.Add(cell);
            }
        }
    }

    private void CutShell(in PropPart part, PropBreak how, List<Solid> pieces)
    {
        int rings = part.Lathe.Length - 1;
        int layers = Math.Min(how.Layers, rings);
        int across = Math.Clamp(how.Pieces / layers, 2, part.Sides);
        for (int layer = 0; layer < layers; layer++)
        {
            int from = rings * layer / layers;
            int to = rings * (layer + 1) / layers;
            int first = (int)(Next() * part.Sides);
            for (int i = 0; i < across; i++)
            {
                int start = Bend(part.Sides, i, across);
                int end = Bend(part.Sides, i + 1, across);
                if (end > start)
                {
                    Solid shard = _shapes.MakeShard(part.Lathe, part.Sides, part.Wall, first + start, end - start, from, to);
                    pieces.Add(shard.Transform(in part.Place));
                }
            }
        }

        Vector2 foot = part.Lathe[0];
        float radius = foot.X - part.Wall;
        if (radius > LeastSize)
        {
            Vector2[] disc = new Vector2[] { new Vector2(radius, foot.Y), new Vector2(radius, foot.Y + part.Wall) };
            Solid bottom = _shapes.MakeLathe(disc, part.Sides, 0);
            pieces.Add(bottom.Transform(in part.Place));
        }
    }

    // Where a shard begins among the sides, now early and now late, so that no two are as wide; the last ends where the first begins.
    private static int Bend(int sides, int shard, int across)
    {
        if (shard == 0 || shard == across)
        {
            return sides * shard / across;
        }

        int bend = ((shard & 1) * 2) - 1;
        int least = sides / (across * 3);
        return (sides * shard / across) + (bend * least);
    }

    private static bool IsApart(ReadOnlySpan<Vector3> others, Vector3 seed, float apart)
    {
        for (int i = 0; i < others.Length; i++)
        {
            if (Vector3.DistanceSquared(others[i], seed) < apart * apart)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsThing(Solid cell, float whole)
    {
        float volume;
        float area;
        Vector3 centre;
        PropShapes.Measure(cell, out volume, out area, out centre);
        Vector3 size = 2 * cell.GetBounds().Extents;
        float least = MathF.Min(size.X, MathF.Min(size.Y, size.Z));
        return volume > whole * LeastShare && least > LeastSize;
    }

    private void ClipFace(Solid solid, int face, float near)
    {
        ReadOnlySpan<int> corners = solid.GetFace(face);
        int first = _corners.Count;
        for (int i = 0; i < corners.Length; i++)
        {
            int from = corners[i];
            int to = corners[(i + 1) % corners.Length];
            float a = _distances[from];
            float b = _distances[to];
            if (a <= 0)
            {
                _corners.Add(_kept[from]);
                if (a == 0)
                {
                    AddRim(_kept[from]);
                }
            }

            if ((a < 0 && b > 0) || (a > 0 && b < 0))
            {
                Vector3 start = solid.GetPoint(from);
                Vector3 cut = start + ((solid.GetPoint(to) - start) * (a / (a - b)));
                int point = FindOrAdd(cut, near);
                _corners.Add(point);
                AddRim(point);
            }
        }

        int count = _corners.Count - first;
        if (count < 3)
        {
            _corners.RemoveRange(first, count);
            return;
        }

        _sizes.Add(count);
    }

    // An edge that is cut belongs to two faces, so its cut is found again by its place.
    private int FindOrAdd(Vector3 point, float near)
    {
        for (int i = 0; i < _rim.Count; i++)
        {
            if (Vector3.DistanceSquared(_points[_rim[i]], point) <= near * near)
            {
                return _rim[i];
            }
        }

        _points.Add(point);
        return _points.Count - 1;
    }

    private void AddRim(int point)
    {
        if (!_rim.Contains(point))
        {
            _rim.Add(point);
        }
    }

    // The points on the plane are the corners of one polygon of no hollows: put in order round their middle, they close the cut.
    private void AddCap(Vector3 normal)
    {
        int count = _rim.Count;
        if (count < 3)
        {
            return;
        }

        Vector3 middle = Vector3.Zero;
        for (int i = 0; i < count; i++)
        {
            middle += _points[_rim[i]] / count;
        }

        Vector3 across = Vector3.Normalize(_points[_rim[0]] - middle);
        Vector3 up = Vector3.Cross(normal, across);
        Span<float> angles = stackalloc float[count];
        Span<int> order = stackalloc int[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 way = _points[_rim[i]] - middle;
            angles[i] = MathF.Atan2(Vector3.Dot(way, up), Vector3.Dot(way, across));
            order[i] = _rim[i];
        }

        angles.Sort(order);
        for (int i = 0; i < count; i++)
        {
            _corners.Add(order[i]);
        }

        _sizes.Add(count);
    }

    private float Next()
    {
        _state ^= _state << 13;
        _state ^= _state >> 17;
        _state ^= _state << 5;
        return (_state >> 8) / 16777216f;
    }
}
