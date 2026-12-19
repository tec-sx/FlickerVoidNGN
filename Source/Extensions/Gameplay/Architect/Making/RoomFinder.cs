using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Gameplay.Architect.Plans;

namespace Straylight.Extensions.Gameplay.Architect.Making;

/// <summary>
/// Finds the room a point is in: the smallest loop of walls around it. The walls' centre lines make a graph of corners; each face of
/// that graph is walked by always turning the sharpest way at each corner, which keeps the face on the left.
/// </summary>
public sealed class RoomFinder
{
    private readonly List<int> _cornerIds = new List<int>();
    private readonly List<Vector2> _points = new List<Vector2>();
    private readonly List<List<int>> _out = new List<List<int>>();
    private readonly HashSet<long> _walked = new HashSet<long>();
    private readonly List<Vector2> _face = new List<Vector2>();
    private readonly List<int> _faceCorners = new List<int>();
    private Vector2[] _buffer = new Vector2[16];

    /// <summary>The bounds across the floor of the smallest loop of walls around the room's point; false when no loop closes it.</summary>
    public bool TryFind(PlanStorey storey, PlanRoom room, out Vector2 min, out Vector2 max)
    {
        min = Vector2.Zero;
        max = Vector2.Zero;
        BuildGraph(storey);
        Vector2 point = new Vector2(room.X, room.Z);
        float best = float.MaxValue;
        bool found = false;
        _walked.Clear();
        for (int from = 0; from < _out.Count; from++)
        {
            List<int> leaving = _out[from];
            for (int e = 0; e < leaving.Count; e++)
            {
                int to = leaving[e];
                if (_walked.Contains(Key(from, to)))
                {
                    continue;
                }

                WalkFace(from, to);
                int count = _face.Count;
                if (count < 3)
                {
                    continue;
                }

                if (_buffer.Length < count)
                {
                    _buffer = new Vector2[count * 2];
                }

                for (int i = 0; i < count; i++)
                {
                    _buffer[i] = _face[i];
                }

                ReadOnlySpan<Vector2> face = new ReadOnlySpan<Vector2>(_buffer, 0, count);
                float area = PlanGeometry.SignedArea(face);
                if (area <= 0 || area >= best || !PlanGeometry.Contains(face, point))
                {
                    continue;
                }

                best = area;
                found = true;
                min = new Vector2(float.MaxValue, float.MaxValue);
                max = new Vector2(float.MinValue, float.MinValue);
                for (int i = 0; i < count; i++)
                {
                    min = Vector2.Min(min, face[i]);
                    max = Vector2.Max(max, face[i]);
                }
            }
        }

        return found;
    }

    /// <summary>Adds every loop of walls that closes a space, its points walked round it counter-clockwise, as tools list rooms.</summary>
    public void FindFaces(PlanStorey storey, List<Vector2[]> faces)
    {
        BuildGraph(storey);
        _walked.Clear();
        for (int from = 0; from < _out.Count; from++)
        {
            List<int> leaving = _out[from];
            for (int e = 0; e < leaving.Count; e++)
            {
                int to = leaving[e];
                if (_walked.Contains(Key(from, to)))
                {
                    continue;
                }

                WalkFace(from, to);
                if (_face.Count < 3)
                {
                    continue;
                }

                Vector2[] face = _face.ToArray();
                float area = PlanGeometry.SignedArea(face);
                if (area > 0)
                {
                    faces.Add(face);
                }
            }
        }
    }

    private void BuildGraph(PlanStorey storey)
    {
        _cornerIds.Clear();
        _points.Clear();
        for (int i = 0; i < _out.Count; i++)
        {
            _out[i].Clear();
        }

        for (int i = 0; i < storey.Corners.Count; i++)
        {
            _cornerIds.Add(storey.Corners[i].Id);
            Vector2 point = PlanGeometry.PointOf(storey.Corners[i]);
            _points.Add(point);
            if (_out.Count <= i)
            {
                _out.Add(new List<int>());
            }
        }

        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            int from = _cornerIds.IndexOf(wall.From);
            int to = _cornerIds.IndexOf(wall.To);
            if (from < 0 || to < 0 || from == to)
            {
                continue;
            }

            AddSorted(from, to);
            AddSorted(to, from);
        }
    }

    // Keeps each corner's leaving edges in order of their angle, counter-clockwise.
    private void AddSorted(int from, int to)
    {
        List<int> leaving = _out[from];
        if (leaving.Contains(to))
        {
            return;
        }

        float angle = AngleOf(from, to);
        int at = leaving.Count;
        while (at > 0 && AngleOf(from, leaving[at - 1]) > angle)
        {
            at--;
        }

        leaving.Insert(at, to);
    }

    private float AngleOf(int from, int to)
    {
        Vector2 way = _points[to] - _points[from];
        return MathF.Atan2(way.Y, way.X);
    }

    private void WalkFace(int startFrom, int startTo)
    {
        _face.Clear();
        _faceCorners.Clear();
        int from = startFrom;
        int to = startTo;
        int guard = 0;
        while (guard < 4096)
        {
            guard++;
            _walked.Add(Key(from, to));
            _face.Add(_points[from]);
            _faceCorners.Add(from);
            List<int> leaving = _out[to];
            int back = leaving.IndexOf(from);
            int nextIndex = back - 1;
            if (nextIndex < 0)
            {
                nextIndex = leaving.Count - 1;
            }

            int next = leaving[nextIndex];
            from = to;
            to = next;
            if (from == startFrom && to == startTo)
            {
                return;
            }
        }
    }

    private static long Key(int from, int to)
    {
        return ((long)from << 32) | (uint)to;
    }
}
