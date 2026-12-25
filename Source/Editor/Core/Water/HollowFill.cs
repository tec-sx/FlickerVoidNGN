using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Extensions.Terrain;

namespace Straylight.Editor.Core.Water;

/// <summary>
/// Finds the shore of a lake from one place in it and a level: the sculpted ground lower than the level is flooded from the place, and
/// the flood's rim is followed where the ground comes through the level, then thinned to few corners. Its memory is kept between calls,
/// as a drag of the level asks each frame.
/// </summary>
public sealed class HollowFill
{
    private const float Step = 1;
    private const int MostCorners = 64;
    private const float LeastTolerance = 0.35f;
    private const byte Dry = 0;
    private const byte Wet = 1;

    // North, east, south and west, on columns and rows.
    private static readonly int[] _aside = new int[] { 0, 1, 0, -1 };
    private static readonly int[] _down = new int[] { -1, 0, 1, 0 };

    private readonly List<int> _open = new List<int>();
    private readonly List<Vector2> _rim = new List<Vector2>();
    private readonly List<int> _ends = new List<int>();
    private readonly List<int> _wetted = new List<int>();
    private byte[] _flood = Array.Empty<byte>();
    private bool[] _kept = Array.Empty<bool>();
    private TerrainTable? _ground;
    private int _stride;
    private int _columns;
    private int _rows;
    private float _level;

    /// <summary>The lake's corners in the world, a little inside of the bank so the ground hides the water's edge.</summary>
    public List<Vector2> Outline { get; } = new List<Vector2>();

    /// <summary>
    /// Floods the ground from the place to the level; false when the place is dry at it or the water would run off the ground's edge,
    /// and then there is no outline.
    /// </summary>
    public bool Fill(TerrainTable ground, Vector2 place, float level)
    {
        Outline.Clear();
        _ground = ground;
        _level = level;
        _stride = Math.Max((int)MathF.Round(Step / ground.Cell), 1);
        _columns = ((ground.SamplesX - 1) / _stride) + 1;
        _rows = ((ground.SamplesZ - 1) / _stride) + 1;
        if (_flood.Length < _columns * _rows)
        {
            _flood = new byte[_columns * _rows];
        }

        for (int i = 0; i < _wetted.Count; i++)
        {
            _flood[_wetted[i]] = Dry;
        }

        _wetted.Clear();
        float cell = ground.Cell * _stride;
        int column = (int)MathF.Round((place.X - ground.Origin.X) / cell);
        int row = (int)MathF.Round((place.Y - ground.Origin.Z) / cell);
        if (column < 1 || row < 1 || column >= _columns - 1 || row >= _rows - 1 || !Flood(column, row))
        {
            return false;
        }

        FollowRim();
        Thin(cell);
        return Outline.Count > 2;
    }

    /// <summary>The lowest place of the ground inside an outline, or its middle where there is no ground.</summary>
    public static Vector3 FindDeepest(TerrainTable ground, ReadOnlySpan<Vector2> outline)
    {
        Vector2 low = new Vector2(float.MaxValue);
        Vector2 high = new Vector2(float.MinValue);
        for (int i = 0; i < outline.Length; i++)
        {
            low = Vector2.Min(low, outline[i]);
            high = Vector2.Max(high, outline[i]);
        }

        Vector2 middle = (low + high) / 2;
        Vector3 deepest = new Vector3(middle.X, float.MaxValue, middle.Y);
        ReadOnlySpan<float> heights = ground.BaseHeights;
        int stride = Math.Max((int)MathF.Round(Step / ground.Cell), 1);
        for (int row = 0; row < ground.SamplesZ; row += stride)
        {
            float z = ground.Origin.Z + (row * ground.Cell);
            if (z < low.Y || z > high.Y)
            {
                continue;
            }

            for (int column = 0; column < ground.SamplesX; column += stride)
            {
                float x = ground.Origin.X + (column * ground.Cell);
                float height = heights[(row * ground.SamplesX) + column] + ground.Origin.Y;
                if (x >= low.X && x <= high.X && height < deepest.Y && Holds(outline, new Vector2(x, z)))
                {
                    deepest = new Vector3(x, height, z);
                }
            }
        }

        return deepest;
    }

    public static float MeasureArea(ReadOnlySpan<Vector2> outline)
    {
        return MathF.Abs(MeasureTurn(outline));
    }

    private static bool Holds(ReadOnlySpan<Vector2> outline, Vector2 place)
    {
        bool inside = false;
        int previous = outline.Length - 1;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i];
            Vector2 b = outline[previous];
            if ((a.Y > place.Y) != (b.Y > place.Y) && place.X < ((b.X - a.X) * (place.Y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                inside = !inside;
            }

            previous = i;
        }

        return inside;
    }

    // The area, above 0 where x runs to z.
    private static float MeasureTurn(ReadOnlySpan<Vector2> outline)
    {
        float twice = 0;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i];
            Vector2 b = outline[(i + 1) % outline.Length];
            twice += (a.X * b.Y) - (b.X * a.Y);
        }

        return twice / 2;
    }

    private float GetHeight(int column, int row)
    {
        TerrainTable ground = _ground!;
        return ground.BaseHeights[(row * _stride * ground.SamplesX) + (column * _stride)] + ground.Origin.Y;
    }

    private bool Flood(int column, int row)
    {
        if (GetHeight(column, row) >= _level)
        {
            return false;
        }

        _open.Clear();
        int first = (row * _columns) + column;
        _open.Add(first);
        _wetted.Add(first);
        _flood[first] = Wet;
        while (_open.Count > 0)
        {
            int cell = _open[_open.Count - 1];
            _open.RemoveAt(_open.Count - 1);
            int x = cell % _columns;
            int z = cell / _columns;
            if (x == 0 || z == 0 || x == _columns - 1 || z == _rows - 1)
            {
                return false;
            }

            for (int side = 0; side < _aside.Length; side++)
            {
                int nextX = x + _aside[side];
                int nextZ = z + _down[side];
                int next = (nextZ * _columns) + nextX;
                if (_flood[next] == Dry && GetHeight(nextX, nextZ) < _level)
                {
                    _flood[next] = Wet;
                    _open.Add(next);
                    _wetted.Add(next);
                }
            }
        }

        return true;
    }

    // Round the flood with the water on the right hand, a place wherever it crosses from a wet sample to the dry one beside it.
    private void FollowRim()
    {
        int start = int.MaxValue;
        for (int i = 0; i < _wetted.Count; i++)
        {
            start = Math.Min(start, _wetted[i]);
        }

        _rim.Clear();
        int x = start % _columns;
        int z = start / _columns;
        int side = 0;
        int most = (_wetted.Count * 4) + 4;
        for (int i = 0; i < most; i++)
        {
            AddCrossing(x, z, side);
            int ahead = (side + 1) % 4;
            int besideX = x + _aside[ahead];
            int besideZ = z + _down[ahead];
            int beyondX = besideX + _aside[side];
            int beyondZ = besideZ + _down[side];
            if (_flood[(besideZ * _columns) + besideX] == Dry)
            {
                side = ahead;
            }
            else if (_flood[(beyondZ * _columns) + beyondX] == Dry)
            {
                x = besideX;
                z = besideZ;
            }
            else
            {
                x = beyondX;
                z = beyondZ;
                side = (side + 3) % 4;
            }

            if ((z * _columns) + x == start && side == 0)
            {
                return;
            }
        }
    }

    private void AddCrossing(int x, int z, int side)
    {
        float wet = GetHeight(x, z);
        float dry = GetHeight(x + _aside[side], z + _down[side]);
        float share = Math.Clamp((_level - wet) / MathF.Max(dry - wet, 1e-4f), 0, 1);
        TerrainTable ground = _ground!;
        float cell = ground.Cell * _stride;
        float placeX = ground.Origin.X + ((x + (_aside[side] * share)) * cell);
        float placeZ = ground.Origin.Z + ((z + (_down[side] * share)) * cell);
        _rim.Add(new Vector2(placeX, placeZ));
    }

    // After Douglas and Peucker, coarser until the corners are few enough to be moved by hand; then out by what it left off.
    private void Thin(float cell)
    {
        int count = _rim.Count;
        if (count < 3)
        {
            return;
        }

        if (_kept.Length < count)
        {
            _kept = new bool[count];
        }

        int far = 0;
        for (int i = 1; i < count; i++)
        {
            if (Vector2.DistanceSquared(_rim[i], _rim[0]) > Vector2.DistanceSquared(_rim[far], _rim[0]))
            {
                far = i;
            }
        }

        float tolerance = LeastTolerance * cell;
        int corners;
        do
        {
            Array.Clear(_kept, 0, count);
            _kept[0] = true;
            _kept[far] = true;
            corners = 2 + Keep(0, far, tolerance) + Keep(far, count, tolerance);
            tolerance *= 1.4f;
        }
        while (corners > MostCorners);

        for (int i = 0; i < count; i++)
        {
            if (_kept[i])
            {
                Outline.Add(_rim[i]);
            }
        }

        Grow(tolerance);
    }

    // Marks the places of a stretch that stand out from the line between its ends, and counts them.
    private int Keep(int from, int to, float tolerance)
    {
        int kept = 0;
        _ends.Clear();
        _ends.Add(from);
        _ends.Add(to);
        while (_ends.Count > 0)
        {
            int last = _ends[_ends.Count - 1];
            int first = _ends[_ends.Count - 2];
            _ends.RemoveRange(_ends.Count - 2, 2);
            Vector2 a = _rim[first];
            Vector2 way = _rim[last % _rim.Count] - a;
            float length = way.Length();
            int farthest = -1;
            float most = tolerance;
            for (int i = first + 1; i < last; i++)
            {
                Vector2 place = _rim[i] - a;
                float away = place.Length();
                if (length > 1e-4f)
                {
                    away = MathF.Abs((place.X * way.Y) - (place.Y * way.X)) / length;
                }

                if (away > most)
                {
                    most = away;
                    farthest = i;
                }
            }

            if (farthest >= 0)
            {
                _kept[farthest] = true;
                kept++;
                _ends.Add(first);
                _ends.Add(farthest);
                _ends.Add(farthest);
                _ends.Add(last);
            }
        }

        return kept;
    }

    private void Grow(float reach)
    {
        int count = Outline.Count;
        ReadOnlySpan<Vector2> outline = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Outline);
        float turn = MathF.Sign(MeasureTurn(outline));
        Vector2[] grown = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 along = outline[(i + 1) % count] - outline[(i + count - 1) % count];
            float length = MathF.Max(along.Length(), 1e-4f);
            grown[i] = outline[i] + (new Vector2(along.Y, -along.X) * (turn * reach / length));
        }

        Outline.Clear();
        Outline.AddRange(grown);
    }
}
