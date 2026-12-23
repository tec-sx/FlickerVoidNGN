using System;
using System.Collections.Generic;
using System.Numerics;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// Outlines laid over each other: the faces they cut the plane into, and which outlines hold each. Every edge is cut where another
/// crosses, touches or lies on it; an outline that touches none is tied to its surroundings by a bridge on either side, so every face
/// is one loop. Used where a plan changes, never in a frame.
/// </summary>
public sealed class PlanOverlay
{
    /// <summary>Points nearer to each other than this are one.</summary>
    public const float Weld = 0.001f;

    private readonly List<Vector2> _loopPoints = new List<Vector2>();
    private readonly List<int> _loopStarts = new List<int>();
    private readonly List<int> _loopLayers = new List<int>();
    private readonly List<Vector2> _points = new List<Vector2>();
    private readonly Dictionary<long, int> _cells = new Dictionary<long, int>();
    private readonly List<int> _from = new List<int>();
    private readonly List<int> _to = new List<int>();
    private readonly List<Cut> _cuts = new List<Cut>();
    private readonly HashSet<long> _edges = new HashSet<long>();
    private readonly List<int> _edgeFrom = new List<int>();
    private readonly List<int> _edgeTo = new List<int>();
    private readonly List<int> _group = new List<int>();
    private readonly List<List<int>> _leaving = new List<List<int>>();
    private readonly Dictionary<long, int> _faceOf = new Dictionary<long, int>();
    private readonly List<Vector2> _facePoints = new List<Vector2>();
    private readonly List<int> _faceStarts = new List<int>();
    private readonly List<uint> _faceLayers = new List<uint>();
    private readonly List<int> _walk = new List<int>();
    private readonly HashSet<long> _wanted = new HashSet<long>();
    private Vector2[] _faceArray = new Vector2[16];
    private Vector2[] _loopArray = new Vector2[16];

    /// <summary>The faces inside at least one outline.</summary>
    public int FaceCount
    {
        get
        {
            return _faceLayers.Count;
        }
    }

    public void Clear()
    {
        _loopPoints.Clear();
        _loopStarts.Clear();
        _loopLayers.Clear();
        _points.Clear();
        _cells.Clear();
        _from.Clear();
        _to.Clear();
        _facePoints.Clear();
        _faceStarts.Clear();
        _faceLayers.Clear();
        _faceOf.Clear();
        _edges.Clear();
        _edgeFrom.Clear();
        _edgeTo.Clear();
    }

    /// <summary>An outline, either way round, on a layer of 0 to 31.</summary>
    public void AddLoop(ReadOnlySpan<Vector2> loop, int layer)
    {
        if (loop.Length < 3)
        {
            return;
        }

        _loopStarts.Add(_loopPoints.Count);
        _loopLayers.Add(layer);
        for (int i = 0; i < loop.Length; i++)
        {
            _loopPoints.Add(loop[i]);
        }

        int first = PointAt(loop[0]);
        int from = first;
        for (int i = 1; i <= loop.Length; i++)
        {
            int to = first;
            if (i < loop.Length)
            {
                to = PointAt(loop[i]);
            }

            if (from != to)
            {
                _from.Add(from);
                _to.Add(to);
            }

            from = to;
        }
    }

    public void Build()
    {
        CutSegments();
        Bridge();
        WalkFaces();
    }

    /// <summary>A face's points counter-clockwise, valid until the next call.</summary>
    public ReadOnlySpan<Vector2> GetFace(int face)
    {
        int start = _faceStarts[face];
        int end = _facePoints.Count;
        if (face + 1 < _faceStarts.Count)
        {
            end = _faceStarts[face + 1];
        }

        int count = end - start;
        if (_faceArray.Length < count)
        {
            _faceArray = new Vector2[count * 2];
        }

        _facePoints.CopyTo(start, _faceArray, 0, count);
        return new ReadOnlySpan<Vector2>(_faceArray, 0, count);
    }

    /// <summary>Bit k is set for a face inside an outline of layer k.</summary>
    public uint GetLayers(int face)
    {
        return _faceLayers[face];
    }

    /// <summary>
    /// The rims of all faces that have every bit of <paramref name="inside"/> and none of <paramref name="outside"/>, together: outer
    /// rims counter-clockwise, the rims of holes in them clockwise, without the points that lie on a straight stretch.
    /// </summary>
    public void GetOutlines(uint inside, uint outside, List<Vector2> points, List<int> sizes)
    {
        points.Clear();
        sizes.Clear();
        _wanted.Clear();
        for (int i = 0; i < _edgeFrom.Count; i++)
        {
            long forth = Key(_edgeFrom[i], _edgeTo[i]);
            long back = Key(_edgeTo[i], _edgeFrom[i]);
            bool left = IsWanted(forth, inside, outside);
            bool right = IsWanted(back, inside, outside);
            if (left && !right)
            {
                _wanted.Add(forth);
            }
            else if (right && !left)
            {
                _wanted.Add(back);
            }
        }

        for (int i = 0; i < _edgeFrom.Count; i++)
        {
            WalkOutline(_edgeFrom[i], _edgeTo[i], points, sizes);
            WalkOutline(_edgeTo[i], _edgeFrom[i], points, sizes);
        }
    }

    private void WalkOutline(int from, int to, List<Vector2> points, List<int> sizes)
    {
        if (!_wanted.Contains(Key(from, to)))
        {
            return;
        }

        _walk.Clear();
        int a = from;
        int b = to;
        while (_wanted.Remove(Key(a, b)))
        {
            _walk.Add(a);
            List<int> leaving = _leaving[b];
            int back = leaving.IndexOf(a);
            int next = -1;
            for (int i = 1; i <= leaving.Count && next < 0; i++)
            {
                int at = (back - i + (leaving.Count * 2)) % leaving.Count;
                if (_wanted.Contains(Key(b, leaving[at])))
                {
                    next = leaving[at];
                }
            }

            if (next < 0)
            {
                break;
            }

            a = b;
            b = next;
        }

        int start = points.Count;
        int count = _walk.Count;
        for (int i = 0; i < count; i++)
        {
            Vector2 before = _points[_walk[(i + count - 1) % count]];
            Vector2 point = _points[_walk[i]];
            Vector2 after = _points[_walk[(i + 1) % count]];
            Vector2 way = Vector2.Normalize(after - before);
            float off = PlanGeometry.Cross(point - before, way);
            if (MathF.Abs(off) > Weld)
            {
                points.Add(point);
            }
        }

        int kept = points.Count - start;
        if (kept < 3)
        {
            points.RemoveRange(start, kept);
            return;
        }

        sizes.Add(kept);
    }

    private bool IsWanted(long key, uint inside, uint outside)
    {
        int face;
        if (!_faceOf.TryGetValue(key, out face) || face < 0)
        {
            return false;
        }

        uint layers = _faceLayers[face];
        return (layers & inside) == inside && (layers & outside) == 0;
    }

    // The number of the point, one within the weld of it being the same.
    private int PointAt(Vector2 point)
    {
        int x = (int)MathF.Round(point.X / Weld);
        int y = (int)MathF.Round(point.Y / Weld);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int near;
                if (_cells.TryGetValue(Key(x + dx, y + dy), out near) && Vector2.DistanceSquared(_points[near], point) <= Weld * Weld)
                {
                    return near;
                }
            }
        }

        int number = _points.Count;
        _points.Add(point);
        _cells[Key(x, y)] = number;
        return number;
    }

    private void CutSegments()
    {
        _cuts.Clear();
        int count = _from.Count;
        for (int i = 0; i < count; i++)
        {
            _cuts.Add(new Cut(i, 0, _from[i]));
            _cuts.Add(new Cut(i, 1, _to[i]));
            for (int j = i + 1; j < count; j++)
            {
                Cross(i, j);
            }
        }

        _cuts.Sort();
        for (int i = 1; i < _cuts.Count; i++)
        {
            Cut before = _cuts[i - 1];
            Cut cut = _cuts[i];
            if (before.Segment == cut.Segment)
            {
                AddEdge(before.Point, cut.Point);
            }
        }
    }

    // Cuts two segments where they cross, and each where an end of the other lies on it, which cuts overlapping ones at their ends.
    private void Cross(int i, int j)
    {
        Vector2 a = _points[_from[i]];
        Vector2 b = _points[_to[i]];
        Vector2 c = _points[_from[j]];
        Vector2 d = _points[_to[j]];
        if (MathF.Max(a.X, b.X) < MathF.Min(c.X, d.X) - Weld || MathF.Max(c.X, d.X) < MathF.Min(a.X, b.X) - Weld ||
            MathF.Max(a.Y, b.Y) < MathF.Min(c.Y, d.Y) - Weld || MathF.Max(c.Y, d.Y) < MathF.Min(a.Y, b.Y) - Weld)
        {
            return;
        }

        bool met = CutAt(i, a, b, _from[j]);
        met |= CutAt(i, a, b, _to[j]);
        met |= CutAt(j, c, d, _from[i]);
        met |= CutAt(j, c, d, _to[i]);
        if (met)
        {
            return;
        }

        double ux = (double)b.X - a.X;
        double uy = (double)b.Y - a.Y;
        double vx = (double)d.X - c.X;
        double vy = (double)d.Y - c.Y;
        double across = (ux * vy) - (uy * vx);
        if (Math.Abs(across) < 1e-12)
        {
            return;
        }

        double wx = (double)c.X - a.X;
        double wy = (double)c.Y - a.Y;
        double t = ((wx * vy) - (wy * vx)) / across;
        double s = ((wx * uy) - (wy * ux)) / across;
        if (t <= 0 || t >= 1 || s <= 0 || s >= 1)
        {
            return;
        }

        int point = PointAt(new Vector2((float)(a.X + (ux * t)), (float)(a.Y + (uy * t))));
        _cuts.Add(new Cut(i, (float)t, point));
        _cuts.Add(new Cut(j, (float)s, point));
    }

    // Cuts the segment at the point when it lies on it; true when the point is on it or at one of its ends.
    private bool CutAt(int segment, Vector2 a, Vector2 b, int point)
    {
        Vector2 at = _points[point];
        Vector2 way = b - a;
        float length = way.Length();
        float along = Vector2.Dot(at - a, way) / length;
        float off = PlanGeometry.Cross(way, at - a) / length;
        if (MathF.Abs(off) > Weld || along < -Weld || along > length + Weld)
        {
            return false;
        }

        if (point != _from[segment] && point != _to[segment])
        {
            _cuts.Add(new Cut(segment, along / length, point));
        }

        return true;
    }

    private bool AddEdge(int from, int to)
    {
        if (from == to)
        {
            return false;
        }

        long key = Key(Math.Min(from, to), Math.Max(from, to));
        if (!_edges.Add(key))
        {
            return false;
        }

        _edgeFrom.Add(from);
        _edgeTo.Add(to);
        return true;
    }

    // Ties every group of edges that hangs together to what is to its left and to its right, so no face has a rim in pieces.
    private void Bridge()
    {
        _group.Clear();
        for (int i = 0; i < _points.Count; i++)
        {
            _group.Add(i);
        }

        for (int i = 0; i < _edgeFrom.Count; i++)
        {
            Join(_edgeFrom[i], _edgeTo[i]);
        }

        int points = _points.Count;
        List<int> groups = new List<int>();
        for (int i = 0; i < points; i++)
        {
            int root = Root(i);
            if (!groups.Contains(root))
            {
                groups.Add(root);
            }
        }

        if (groups.Count < 2)
        {
            return;
        }

        int[] of = new int[points];
        for (int i = 0; i < points; i++)
        {
            of[i] = Root(i);
        }

        for (int g = 0; g < groups.Count; g++)
        {
            int left = -1;
            int right = -1;
            for (int i = 0; i < points; i++)
            {
                if (of[i] != groups[g])
                {
                    continue;
                }

                if (left < 0 || _points[i].X < _points[left].X)
                {
                    left = i;
                }

                if (right < 0 || _points[i].X > _points[right].X)
                {
                    right = i;
                }
            }

            BridgeFrom(left, -1);
            BridgeFrom(right, 1);
        }
    }

    // A bridge from the point along x to the first edge there, cutting it; none when nothing lies that way.
    private void BridgeFrom(int point, float way)
    {
        Vector2 at = _points[point];
        float best = float.MaxValue;
        int hit = -1;
        for (int i = 0; i < _edgeFrom.Count; i++)
        {
            if (_edgeFrom[i] == point || _edgeTo[i] == point)
            {
                continue;
            }

            Vector2 a = _points[_edgeFrom[i]];
            Vector2 b = _points[_edgeTo[i]];
            float low = MathF.Min(a.Y, b.Y);
            float high = MathF.Max(a.Y, b.Y);
            if (at.Y < low - Weld || at.Y > high + Weld)
            {
                continue;
            }

            float distance;
            if (high - low <= Weld)
            {
                distance = MathF.Min((a.X - at.X) * way, (b.X - at.X) * way);
            }
            else
            {
                float t = Math.Clamp((at.Y - a.Y) / (b.Y - a.Y), 0, 1);
                distance = (a.X + ((b.X - a.X) * t) - at.X) * way;
            }

            if (distance > Weld && distance < best)
            {
                best = distance;
                hit = i;
            }
        }

        if (hit < 0)
        {
            return;
        }

        int from = _edgeFrom[hit];
        int to = _edgeTo[hit];
        int met = PointAt(new Vector2(at.X + (best * way), at.Y));
        AddEdge(point, met);
        if (met == from || met == to)
        {
            return;
        }

        _edges.Remove(Key(Math.Min(from, to), Math.Max(from, to)));
        _edgeFrom.RemoveAt(hit);
        _edgeTo.RemoveAt(hit);
        AddEdge(from, met);
        AddEdge(met, to);
    }

    private int Root(int point)
    {
        while (_group[point] != point)
        {
            _group[point] = _group[_group[point]];
            point = _group[point];
        }

        return point;
    }

    private void Join(int first, int second)
    {
        int a = Root(first);
        int b = Root(second);
        _group[a] = b;
    }

    private void WalkFaces()
    {
        for (int i = 0; i < _leaving.Count; i++)
        {
            _leaving[i].Clear();
        }

        while (_leaving.Count < _points.Count)
        {
            _leaving.Add(new List<int>());
        }

        for (int i = 0; i < _edgeFrom.Count; i++)
        {
            AddLeaving(_edgeFrom[i], _edgeTo[i]);
            AddLeaving(_edgeTo[i], _edgeFrom[i]);
        }

        for (int i = 0; i < _edgeFrom.Count; i++)
        {
            WalkFace(_edgeFrom[i], _edgeTo[i]);
            WalkFace(_edgeTo[i], _edgeFrom[i]);
        }
    }

    // Keeps the edges leaving a point in order of their angle, counter-clockwise.
    private void AddLeaving(int from, int to)
    {
        List<int> leaving = _leaving[from];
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

    private void WalkFace(int from, int to)
    {
        if (_faceOf.ContainsKey(Key(from, to)))
        {
            return;
        }

        int start = _facePoints.Count;
        int face = _faceLayers.Count;
        int a = from;
        int b = to;
        _walk.Clear();
        do
        {
            _faceOf[Key(a, b)] = face;
            _walk.Add(a);
            _facePoints.Add(_points[a]);
            List<int> leaving = _leaving[b];
            int next = leaving.IndexOf(a) - 1;
            if (next < 0)
            {
                next = leaving.Count - 1;
            }

            a = b;
            b = leaving[next];
        }
        while (a != from || b != to);

        _faceStarts.Add(start);
        _faceLayers.Add(0);
        ReadOnlySpan<Vector2> points = GetFace(face);
        uint layers = 0;
        if (PlanGeometry.SignedArea(points) > Weld * Weld)
        {
            Vector2 inside = FindInside(points);
            layers = LayersAt(inside);
        }

        if (layers != 0)
        {
            _faceLayers[face] = layers;
            return;
        }

        // The outside, and a gap no outline holds, is no face.
        _facePoints.RemoveRange(start, _facePoints.Count - start);
        _faceStarts.RemoveAt(face);
        _faceLayers.RemoveAt(face);
        for (int i = 0; i < _walk.Count; i++)
        {
            int next = _walk[(i + 1) % _walk.Count];
            _faceOf[Key(_walk[i], next)] = -1;
        }
    }

    // A point within the loop: the middle of its first ear with no other point in it.
    private static Vector2 FindInside(ReadOnlySpan<Vector2> loop)
    {
        int count = loop.Length;
        Vector2 best = loop[0];
        float largest = 0;
        for (int i = 0; i < count; i++)
        {
            Vector2 a = loop[(i + count - 1) % count];
            Vector2 b = loop[i];
            Vector2 c = loop[(i + 1) % count];
            float area = PlanGeometry.Cross(b - a, c - a);
            if (area <= largest)
            {
                continue;
            }

            bool empty = true;
            for (int p = 0; p < count && empty; p++)
            {
                Vector2 point = loop[p];
                bool within = PlanGeometry.Cross(b - a, point - a) > 0 && PlanGeometry.Cross(c - b, point - b) > 0 && PlanGeometry.Cross(a - c, point - c) > 0;
                empty = !within;
            }

            if (empty)
            {
                largest = area;
                best = (a + b + c) / 3;
            }
        }

        return best;
    }

    private uint LayersAt(Vector2 point)
    {
        uint layers = 0;
        for (int i = 0; i < _loopStarts.Count; i++)
        {
            int start = _loopStarts[i];
            int end = _loopPoints.Count;
            if (i + 1 < _loopStarts.Count)
            {
                end = _loopStarts[i + 1];
            }

            int count = end - start;
            if (_loopArray.Length < count)
            {
                _loopArray = new Vector2[count * 2];
            }

            _loopPoints.CopyTo(start, _loopArray, 0, count);
            ReadOnlySpan<Vector2> loop = new ReadOnlySpan<Vector2>(_loopArray, 0, count);
            if (PlanGeometry.Contains(loop, point))
            {
                layers |= 1u << _loopLayers[i];
            }
        }

        return layers;
    }

    private static long Key(int from, int to)
    {
        return ((long)from << 32) | (uint)to;
    }

    /// <summary>A place along a segment where it is cut, and the point there.</summary>
    private readonly struct Cut : IComparable<Cut>
    {
        public readonly int Segment;
        public readonly float Along;
        public readonly int Point;

        public Cut(int segment, float along, int point)
        {
            Segment = segment;
            Along = along;
            Point = point;
        }

        public int CompareTo(Cut other)
        {
            if (Segment != other.Segment)
            {
                return Segment.CompareTo(other.Segment);
            }

            return Along.CompareTo(other.Along);
        }
    }
}
