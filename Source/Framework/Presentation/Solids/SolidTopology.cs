using System;
using System.Collections.Generic;

namespace Straylight.Framework.Presentation.Solids;

/// <summary>
/// How a solid's points, edges and faces meet: the two faces at each edge, the edges round each point in order, and the loops and
/// rings that run through quads as Blender's do. A loop follows an edge straight on through every point with four edges and ends at
/// any other; a ring crosses quads to the edge opposite and ends at a face that is not a quad. Works on the solid it was made from;
/// the lists it fills are the caller's, cleared first.
/// </summary>
public sealed class SolidTopology
{
    private readonly Solid _solid;
    private readonly SolidEdge[] _edges;
    private readonly Dictionary<long, int> _rows;
    private readonly int[] _along;
    private readonly int[] _back;
    private readonly int[] _pointFaceStarts;
    private readonly int[] _pointFaces;
    private readonly List<int> _neighbours = new List<int>(8);
    private readonly List<SolidEdge> _backEdges = new List<SolidEdge>(16);
    private readonly List<SolidEdge> _alongEdges = new List<SolidEdge>(16);
    private readonly List<int> _backFaces = new List<int>(16);
    private readonly List<int> _alongFaces = new List<int>(16);

    public SolidTopology(Solid solid)
    {
        _solid = solid;
        ReadOnlySpan<int> corners = solid.Corners;
        int faceCount = solid.FaceCount;

        // Every edge is met twice, once each way, so the edges are half the corners.
        long[] keys = new long[corners.Length / 2];
        int count = 0;
        for (int face = 0; face < faceCount; face++)
        {
            ReadOnlySpan<int> points = solid.GetFace(face);
            for (int corner = 0; corner < points.Length; corner++)
            {
                int from = points[corner];
                int to = points[NextCorner(corner, points.Length)];
                if (from < to)
                {
                    keys[count] = SolidEdge.KeyOf(from, to);
                    count++;
                }
            }
        }

        Array.Sort(keys);
        _edges = new SolidEdge[keys.Length];
        _rows = new Dictionary<long, int>(keys.Length);
        for (int i = 0; i < keys.Length; i++)
        {
            int a = (int)(keys[i] >> 32);
            int b = (int)(keys[i] & 0xFFFFFFFF);
            _edges[i] = new SolidEdge(a, b);
            _rows.Add(keys[i], i);
        }

        _along = new int[keys.Length];
        _back = new int[keys.Length];
        _pointFaceStarts = new int[solid.PointCount + 1];
        for (int face = 0; face < faceCount; face++)
        {
            ReadOnlySpan<int> points = solid.GetFace(face);
            for (int corner = 0; corner < points.Length; corner++)
            {
                int from = points[corner];
                int to = points[NextCorner(corner, points.Length)];
                SolidEdge edge = SolidEdge.Of(from, to);
                int row = _rows[edge.Key];
                if (from == edge.A)
                {
                    _along[row] = face;
                }
                else
                {
                    _back[row] = face;
                }

                _pointFaceStarts[from + 1]++;
            }
        }

        for (int point = 0; point < solid.PointCount; point++)
        {
            _pointFaceStarts[point + 1] += _pointFaceStarts[point];
        }

        _pointFaces = new int[corners.Length];
        int[] filled = new int[solid.PointCount];
        for (int face = 0; face < faceCount; face++)
        {
            ReadOnlySpan<int> points = solid.GetFace(face);
            for (int corner = 0; corner < points.Length; corner++)
            {
                int point = points[corner];
                _pointFaces[_pointFaceStarts[point] + filled[point]] = face;
                filled[point]++;
            }
        }
    }

    public Solid Solid
    {
        get
        {
            return _solid;
        }
    }

    /// <summary>Every edge once, by their points' numbers in order.</summary>
    public ReadOnlySpan<SolidEdge> Edges
    {
        get
        {
            return _edges;
        }
    }

    public bool Has(SolidEdge edge)
    {
        return _rows.ContainsKey(edge.Key);
    }

    /// <summary>The face that runs from the edge's first point to its second.</summary>
    public int GetAlong(SolidEdge edge)
    {
        return _along[_rows[edge.Key]];
    }

    /// <summary>The face that runs from the edge's second point back to its first.</summary>
    public int GetBack(SolidEdge edge)
    {
        return _back[_rows[edge.Key]];
    }

    /// <summary>The face's edges in the order of its corners.</summary>
    public void GetFaceEdges(int face, List<SolidEdge> into)
    {
        into.Clear();
        ReadOnlySpan<int> points = _solid.GetFace(face);
        for (int corner = 0; corner < points.Length; corner++)
        {
            int next = points[NextCorner(corner, points.Length)];
            SolidEdge edge = SolidEdge.Of(points[corner], next);
            into.Add(edge);
        }
    }

    /// <summary>The edges that meet at the point, going round it by the faces between them; none for a point where the faces do not close into one fan.</summary>
    public void GetPointEdges(int point, List<SolidEdge> into)
    {
        into.Clear();
        if (!FindNeighbours(point))
        {
            return;
        }

        for (int i = 0; i < _neighbours.Count; i++)
        {
            SolidEdge edge = SolidEdge.Of(point, _neighbours[i]);
            into.Add(edge);
        }
    }

    /// <summary>
    /// The edges of the loop through the edge, from the end beyond its first point to the end beyond its second, or all round when it
    /// closes. It goes straight on at a point with four edges, to the edge across from the one it came by, and ends at any other.
    /// </summary>
    public void GetEdgeLoop(SolidEdge edge, List<SolidEdge> into)
    {
        into.Clear();
        _backEdges.Clear();
        bool closed = Walk(edge, edge.B, edge.A, _backEdges);
        for (int i = _backEdges.Count - 1; i >= 0; i--)
        {
            into.Add(_backEdges[i]);
        }

        into.Add(edge);
        if (closed)
        {
            return;
        }

        _alongEdges.Clear();
        Walk(edge, edge.A, edge.B, _alongEdges);
        into.AddRange(_alongEdges);
    }

    /// <summary>The edges parallel to this one across quads, in order from the face that runs back to the face that runs along, or all round when they close.</summary>
    public void GetEdgeRing(SolidEdge edge, List<SolidEdge> into)
    {
        FindRing(edge);
        into.Clear();
        for (int i = _backEdges.Count - 1; i >= 0; i--)
        {
            into.Add(_backEdges[i]);
        }

        into.Add(edge);
        into.AddRange(_alongEdges);
    }

    /// <summary>The quads between the edges of the ring through this edge, in the ring's order.</summary>
    public void GetFaceLoop(SolidEdge edge, List<int> into)
    {
        FindRing(edge);
        into.Clear();
        for (int i = _backFaces.Count - 1; i >= 0; i--)
        {
            into.Add(_backFaces[i]);
        }

        into.AddRange(_alongFaces);
    }

    private static int NextCorner(int corner, int count)
    {
        int next = corner + 1;
        if (next == count)
        {
            return 0;
        }

        return next;
    }

    // Follows the loop from the edge, coming from away and on past the pivot; true when it comes back to the edge it began on.
    private bool Walk(SolidEdge first, int away, int pivot, List<SolidEdge> found)
    {
        int from = away;
        int at = pivot;
        int limit = _edges.Length;
        while (found.Count < limit)
        {
            if (!FindNeighbours(at) || _neighbours.Count != 4)
            {
                return false;
            }

            int index = _neighbours.IndexOf(from);
            int across = _neighbours[(index + 2) % 4];
            SolidEdge next = SolidEdge.Of(at, across);
            if (next == first)
            {
                return true;
            }

            found.Add(next);
            from = at;
            at = across;
        }

        return false;
    }

    private void FindRing(SolidEdge edge)
    {
        _backEdges.Clear();
        _backFaces.Clear();
        _alongEdges.Clear();
        _alongFaces.Clear();
        int back = GetBack(edge);
        bool closed = Cross(edge, back, _backEdges, _backFaces);
        if (!closed)
        {
            int along = GetAlong(edge);
            Cross(edge, along, _alongEdges, _alongFaces);
        }
    }

    // Crosses quads away from the edge, starting into the face given; true when the ring closes back on the edge.
    private bool Cross(SolidEdge first, int face, List<SolidEdge> edges, List<int> faces)
    {
        SolidEdge current = first;
        int into = face;
        while (_solid.GetFace(into).Length == 4 && faces.Count <= _solid.FaceCount)
        {
            SolidEdge opposite = GetOpposite(into, current);
            faces.Add(into);
            if (opposite == first)
            {
                return true;
            }

            edges.Add(opposite);
            int row = _rows[opposite.Key];
            if (_along[row] == into)
            {
                into = _back[row];
            }
            else
            {
                into = _along[row];
            }

            current = opposite;
        }

        return false;
    }

    private SolidEdge GetOpposite(int quad, SolidEdge edge)
    {
        ReadOnlySpan<int> points = _solid.GetFace(quad);
        for (int corner = 0; corner < 4; corner++)
        {
            int next = points[(corner + 1) % 4];
            SolidEdge side = SolidEdge.Of(points[corner], next);
            if (side == edge)
            {
                int across = points[(corner + 2) % 4];
                int beyond = points[(corner + 3) % 4];
                return SolidEdge.Of(across, beyond);
            }
        }

        throw new ArgumentException("The edge " + edge + " is not on face " + quad + ".", nameof(edge));
    }

    // The points joined to this one, going round it; false unless the faces at the point close into one fan.
    private bool FindNeighbours(int point)
    {
        _neighbours.Clear();
        int start = _pointFaceStarts[point];
        int faceCount = _pointFaceStarts[point + 1] - start;
        if (faceCount == 0)
        {
            return false;
        }

        int first = GetNext(_pointFaces[start], point);
        int to = first;
        do
        {
            _neighbours.Add(to);

            // The face that runs from this neighbour into the point has, after the point, the next neighbour round it.
            int turn = GetFaceRunning(point, to);
            to = GetNext(turn, point);
            if (_neighbours.Count > faceCount)
            {
                _neighbours.Clear();
                return false;
            }
        }
        while (to != first);

        if (_neighbours.Count != faceCount)
        {
            _neighbours.Clear();
            return false;
        }

        return true;
    }

    // The face with an edge running from the point given into this one.
    private int GetFaceRunning(int point, int from)
    {
        SolidEdge edge = SolidEdge.Of(from, point);
        int row = _rows[edge.Key];
        if (edge.A == from)
        {
            return _along[row];
        }

        return _back[row];
    }

    // The point after this one in the face.
    private int GetNext(int face, int point)
    {
        ReadOnlySpan<int> points = _solid.GetFace(face);
        for (int corner = 0; corner < points.Length; corner++)
        {
            if (points[corner] == point)
            {
                return points[NextCorner(corner, points.Length)];
            }
        }

        throw new ArgumentException("Point " + point + " is not on face " + face + ".", nameof(point));
    }
}
