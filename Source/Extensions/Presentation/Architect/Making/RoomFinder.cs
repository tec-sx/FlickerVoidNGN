using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// Finds the room a point is in: the smallest loop of walls around it. The walls' centre lines make a graph of corners; each face of
/// that graph is walked by always turning the sharpest way at each corner, which keeps the face on the left, an arc's points on it.
/// </summary>
public sealed class RoomFinder
{
    private readonly List<int> _cornerIds = new List<int>();
    private readonly List<Vector2> _points = new List<Vector2>();
    private readonly List<List<int>> _out = new List<List<int>>();
    private readonly HashSet<long> _walked = new HashSet<long>();
    private readonly List<Vector2> _face = new List<Vector2>();
    private readonly List<int> _faceCorners = new List<int>();
    private readonly List<PlanWall> _faceWalls = new List<PlanWall>();
    private readonly List<long> _faceKeys = new List<long>();
    private readonly Dictionary<long, PlanWall> _edgeWalls = new Dictionary<long, PlanWall>();
    private readonly List<Vector2> _path = new List<Vector2>();
    private PlanStorey? _storey;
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

    /// <summary>
    /// Adds every area the walls close, as <see cref="FindFaces"/> finds them, with each edge's wall and whether the outside is beyond it;
    /// a wall with a loose end standing into an area is left out of its outline.
    /// </summary>
    public void FindAreas(PlanStorey storey, List<RoomArea> areas)
    {
        BuildGraph(storey);
        _walked.Clear();
        List<Vector2[]> points = new List<Vector2[]>();
        List<PlanWall[]> walls = new List<PlanWall[]>();
        List<long[]> keys = new List<long[]>();
        List<float> sizes = new List<float>();
        Dictionary<long, int> faceOf = new Dictionary<long, int>();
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
                int face = points.Count;
                Vector2[] facePoints = _face.ToArray();
                long[] faceKeys = _faceKeys.ToArray();
                points.Add(facePoints);
                walls.Add(_faceWalls.ToArray());
                keys.Add(faceKeys);
                sizes.Add(PlanGeometry.SignedArea(facePoints));
                for (int i = 0; i < faceKeys.Length; i++)
                {
                    faceOf[faceKeys[i]] = face;
                }
            }
        }

        for (int face = 0; face < points.Count; face++)
        {
            if (sizes[face] <= 0 || points[face].Length < 3)
            {
                continue;
            }

            long[] faceKeys = keys[face];
            List<Vector2> outline = new List<Vector2>(points[face]);
            List<PlanWall> along = new List<PlanWall>(walls[face]);
            List<bool> outer = new List<bool>(faceKeys.Length);
            for (int i = 0; i < faceKeys.Length; i++)
            {
                long key = faceKeys[i];
                long twin = (key << 32) | (long)((ulong)key >> 32);
                int other;
                bool open = !faceOf.TryGetValue(twin, out other) || sizes[other] <= 0;
                outer.Add(open);
            }

            RemoveSpikes(outline, along, outer);
            if (outline.Count >= 3)
            {
                areas.Add(new RoomArea(outline.ToArray(), along.ToArray(), outer.ToArray()));
            }
        }
    }

    // A wall walked in and out again, A to B and back to A, leaves the outline: the edge from the point before takes the one after's.
    private static void RemoveSpikes(List<Vector2> outline, List<PlanWall> walls, List<bool> outer)
    {
        bool removed = true;
        while (removed && outline.Count >= 3)
        {
            removed = false;
            int count = outline.Count;
            for (int i = 0; i < count; i++)
            {
                int before = (i + count - 1) % count;
                int after = (i + 1) % count;
                if (Vector2.DistanceSquared(outline[before], outline[after]) > 1e-8f)
                {
                    continue;
                }

                walls[before] = walls[after];
                outer[before] = outer[after];
                int first = Math.Max(i, after);
                int second = Math.Min(i, after);
                outline.RemoveAt(first);
                walls.RemoveAt(first);
                outer.RemoveAt(first);
                outline.RemoveAt(second);
                walls.RemoveAt(second);
                outer.RemoveAt(second);
                removed = true;
                break;
            }
        }
    }

    private void BuildGraph(PlanStorey storey)
    {
        _storey = storey;
        _cornerIds.Clear();
        _points.Clear();
        _edgeWalls.Clear();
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

            long forth = Key(from, to);
            long back = Key(to, from);
            if (_edgeWalls.ContainsKey(forth))
            {
                continue;
            }

            _edgeWalls[forth] = wall;
            _edgeWalls[back] = wall;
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

    // The angle the wall from one corner to the other leaves at: along its first piece, for an arc.
    private float AngleOf(int from, int to)
    {
        Vector2 way = _points[to] - _points[from];
        PlanWall? wall;
        if (_storey is not null && _edgeWalls.TryGetValue(Key(from, to), out wall) && wall.IsArc)
        {
            way = PlanGeometry.GetLeaving(_storey, wall, _cornerIds[from]);
        }

        return MathF.Atan2(way.Y, way.X);
    }

    // An arc's inner points walking its wall from one corner to the other.
    private void AddArcPoints(int from, int to)
    {
        PlanWall? wall;
        if (_storey is null || !_edgeWalls.TryGetValue(Key(from, to), out wall) || !wall.IsArc)
        {
            return;
        }

        PlanGeometry.TryGetPath(_storey, wall, _path);
        bool backwards = wall.From != _cornerIds[from];
        int last = _path.Count - 1;
        for (int i = 1; i < last; i++)
        {
            int at = i;
            if (backwards)
            {
                at = last - i;
            }

            _face.Add(_path[at]);
        }
    }

    private void WalkFace(int startFrom, int startTo)
    {
        _face.Clear();
        _faceCorners.Clear();
        _faceWalls.Clear();
        _faceKeys.Clear();
        int from = startFrom;
        int to = startTo;
        int guard = 0;
        while (guard < 4096)
        {
            guard++;
            _walked.Add(Key(from, to));
            _face.Add(_points[from]);
            _faceCorners.Add(from);
            int arcStart = _face.Count;
            AddArcPoints(from, to);
            PlanWall wall = _edgeWalls[Key(from, to)];
            long key = Key(from, to);
            for (int i = arcStart - 1; i < _face.Count; i++)
            {
                _faceWalls.Add(wall);
                _faceKeys.Add(key);
            }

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
