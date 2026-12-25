using System;
using System.Collections.Generic;
using System.Numerics;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// The straight skeleton of an outline: for each edge the face that shrinks from it as all edges move inwards alike, and how far each
/// of its points lies from the edge. A roof of one pitch stands on it. Used where a plan changes, never in a frame.
/// </summary>
public sealed class StraightSkeleton
{
    public const int MostPoints = 256;

    private const float Touch = 0.001f;
    private const float Joined = 0.005f;
    private const float Still = 1e-6f;

    private readonly List<Vector2> _starts = new List<Vector2>();
    private readonly List<Vector2> _ends = new List<Vector2>();
    private readonly List<Vector2> _ways = new List<Vector2>();
    private readonly List<Vector2> _normals = new List<Vector2>();
    private readonly List<float> _offsets = new List<float>();
    private readonly List<Node> _nodes = new List<Node>();
    private readonly List<Arc> _arcs = new List<Arc>();
    private readonly List<bool> _used = new List<bool>();
    private readonly List<Vector2> _facePoints = new List<Vector2>();
    private readonly List<float> _faceDistances = new List<float>();
    private readonly List<int> _faceStarts = new List<int>();

    /// <summary>What went wrong in the last <see cref="Build"/>; empty for nothing.</summary>
    public string Problem { get; private set; } = string.Empty;

    public int EdgeCount
    {
        get
        {
            return _starts.Count;
        }
    }

    /// <summary>Folds the outline: loops one after the other, the first counter-clockwise, holes clockwise, no point on a straight line.</summary>
    public bool Build(ReadOnlySpan<Vector2> points, ReadOnlySpan<int> sizes)
    {
        Clear();
        if (points.Length > MostPoints)
        {
            Problem = "it has over 256 corners";
            return false;
        }

        int first = 0;
        for (int i = 0; i < sizes.Length; i++)
        {
            ReadOnlySpan<Vector2> loop = points.Slice(first, sizes[i]);
            if (!AddLoop(loop))
            {
                Problem = "it has an edge of no length";
                return false;
            }

            first += sizes[i];
        }

        if (!Shrink())
        {
            Problem = "it could not be folded";
            return false;
        }

        for (int e = 0; e < _starts.Count; e++)
        {
            if (!WalkFace(e))
            {
                Problem = "a side of it does not close";
                return false;
            }
        }

        _faceStarts.Add(_facePoints.Count);
        return true;
    }

    /// <summary>The edge's face, counter-clockwise, the edge's two ends first.</summary>
    public ReadOnlySpan<Vector2> GetFace(int edge)
    {
        int first = _faceStarts[edge];
        int count = _faceStarts[edge + 1] - first;
        ReadOnlySpan<Vector2> all = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_facePoints);
        return all.Slice(first, count);
    }

    /// <summary>How far each point of the edge's face lies from the edge's line.</summary>
    public ReadOnlySpan<float> GetDistances(int edge)
    {
        int first = _faceStarts[edge];
        int count = _faceStarts[edge + 1] - first;
        ReadOnlySpan<float> all = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_faceDistances);
        return all.Slice(first, count);
    }

    /// <summary>How far the point lies inwards of the edge's line.</summary>
    public float GetDistance(int edge, Vector2 point)
    {
        return Vector2.Dot(_normals[edge], point) - _offsets[edge];
    }

    public Vector2 GetNormal(int edge)
    {
        return _normals[edge];
    }

    private void Clear()
    {
        Problem = string.Empty;
        _starts.Clear();
        _ends.Clear();
        _ways.Clear();
        _normals.Clear();
        _offsets.Clear();
        _nodes.Clear();
        _arcs.Clear();
        _facePoints.Clear();
        _faceDistances.Clear();
        _faceStarts.Clear();
    }

    private bool AddLoop(ReadOnlySpan<Vector2> loop)
    {
        int first = _starts.Count;
        int count = loop.Length;
        for (int i = 0; i < count; i++)
        {
            Vector2 start = loop[i];
            Vector2 end = loop[(i + 1) % count];
            Vector2 along = end - start;
            float length = along.Length();
            if (length < Touch)
            {
                return false;
            }

            Vector2 way = along / length;
            Vector2 normal = PlanGeometry.Left(way);
            _starts.Add(start);
            _ends.Add(end);
            _ways.Add(way);
            _normals.Add(normal);
            _offsets.Add(Vector2.Dot(normal, start));
        }

        for (int i = 0; i < count; i++)
        {
            int before = first + ((i + count - 1) % count);
            Node node = new Node(before, first + i, loop[i], 0);
            _nodes.Add(node);
        }

        for (int i = 0; i < count; i++)
        {
            Node node = _nodes[first + i];
            Node next = _nodes[first + ((i + 1) % count)];
            Link(node, next);
        }

        return true;
    }

    // Moves the front inwards from one event to the next until nothing of it is left.
    private bool Shrink()
    {
        float now = 0;
        int left = (_nodes.Count * 16) + 64;
        while (_nodes.Count > 0)
        {
            left--;
            Node? closing;
            Node? splitting;
            Node? hit;
            float time = FindNext(now, out closing, out splitting, out hit);
            if (left < 0 || time == float.MaxValue)
            {
                return false;
            }

            now = time;
            if (splitting is not null)
            {
                Split(splitting, hit!, now);
            }
            else
            {
                Close(closing!, now);
            }
        }

        return true;
    }

    private float FindNext(float now, out Node? closing, out Node? splitting, out Node? hit)
    {
        closing = null;
        splitting = null;
        hit = null;
        float best = float.MaxValue;
        for (int i = 0; i < _nodes.Count; i++)
        {
            Node node = _nodes[i];
            node.At = GetPlace(node, now);
            node.Moves = GetMove(node);
        }

        for (int i = 0; i < _nodes.Count; i++)
        {
            Node node = _nodes[i];
            Vector2 way = _ways[node.After];
            float length = Vector2.Dot(node.Next.At - node.At, way);
            float rate = Vector2.Dot(node.Next.Moves - node.Moves, way);
            if (rate > -Still)
            {
                continue;
            }

            float time = now + (MathF.Max(length, 0) / -rate);
            if (time < best)
            {
                best = time;
                closing = node;
            }
        }

        for (int i = 0; i < _nodes.Count; i++)
        {
            Node node = _nodes[i];
            float turn = PlanGeometry.Cross(_ways[node.Before], _ways[node.After]);
            if (turn > -1e-5f)
            {
                continue;
            }

            for (int g = 0; g < _nodes.Count; g++)
            {
                Node from = _nodes[g];
                if (from == node || from.Next == node)
                {
                    continue;
                }

                float time = GetHit(node, from, now);
                if (time < best - Still)
                {
                    best = time;
                    splitting = node;
                    hit = from;
                }
            }
        }

        return best;
    }

    // When the corner pointing inwards reaches the front's edge from the node to the next; never when it passes beside it.
    private float GetHit(Node node, Node from, float now)
    {
        int edge = from.After;
        Vector2 normal = _normals[edge];
        float apart = Vector2.Dot(node.At, normal) - _offsets[edge] - now;
        float rate = Vector2.Dot(node.Moves, normal) - 1;
        if (apart < -Touch || rate > -Still)
        {
            return float.MaxValue;
        }

        float wait = MathF.Max(apart, 0) / -rate;
        Vector2 at = node.At + (node.Moves * wait);
        Vector2 start = from.At + (from.Moves * wait);
        Vector2 end = from.Next.At + (from.Next.Moves * wait);
        Vector2 way = _ways[edge];
        float along = Vector2.Dot(at - start, way);
        float length = Vector2.Dot(end - start, way);
        if (along < -Touch || along > length + Touch)
        {
            return float.MaxValue;
        }

        return now + wait;
    }

    private void Close(Node node, float now)
    {
        Node next = node.Next;
        Vector2 first = GetPlace(node, now);
        Vector2 second = GetPlace(next, now);
        Vector2 met = (first + second) / 2;
        End(node, met, now);
        End(next, met, now);
        if (next.Next == node)
        {
            return;
        }

        Node made = new Node(node.Before, next.After, met, now);
        Link(node.Previous, made);
        Link(made, next.Next);
        _nodes.Add(made);
        Settle(made, now);
    }

    private void Split(Node node, Node from, float now)
    {
        Vector2 at = GetPlace(node, now);
        Node to = from.Next;
        End(node, at, now);
        Node first = new Node(node.Before, from.After, at, now);
        Node second = new Node(from.After, node.After, at, now);
        Node previous = node.Previous;
        Node next = node.Next;
        Link(previous, first);
        Link(first, to);
        Link(from, second);
        Link(second, next);
        _nodes.Add(first);
        _nodes.Add(second);
        Settle(first, now);
        if (_nodes.Contains(second))
        {
            Settle(second, now);
        }
    }

    // A corner between two edges that have met along their length runs along their ridge at once; a ring of two is no ring.
    private void Settle(Node node, float now)
    {
        while (true)
        {
            Node next = node.Next;
            Node previous = node.Previous;
            if (next == previous)
            {
                Vector2 last = GetPlace(next, now);
                End(next, last, now);
                End(node, node.Start, now);
                AddArc(node.Before, node.After, node.Start, last, now, now);
                return;
            }

            if (Vector2.Dot(_normals[node.Before], _normals[node.After]) > -0.99999f)
            {
                return;
            }

            Vector2 nextAt = GetPlace(next, now);
            Vector2 previousAt = GetPlace(previous, now);
            Node made;
            if (Vector2.DistanceSquared(nextAt, node.Start) <= Vector2.DistanceSquared(previousAt, node.Start))
            {
                AddArc(node.Before, node.After, node.Start, nextAt, now, now);
                End(next, nextAt, now);
                made = new Node(node.Before, next.After, nextAt, now);
                Link(previous, made);
                Link(made, next.Next);
            }
            else
            {
                AddArc(node.Before, node.After, node.Start, previousAt, now, now);
                End(previous, previousAt, now);
                made = new Node(previous.Before, node.After, previousAt, now);
                Link(previous.Previous, made);
                Link(made, next);
            }

            _nodes.Remove(node);
            _nodes.Add(made);
            node = made;
        }
    }

    private void End(Node node, Vector2 at, float now)
    {
        AddArc(node.Before, node.After, node.Start, at, node.Since, now);
        _nodes.Remove(node);
    }

    private void AddArc(int before, int after, Vector2 from, Vector2 to, float since, float until)
    {
        if (Vector2.DistanceSquared(from, to) > Touch * Touch)
        {
            _arcs.Add(new Arc(before, after, from, to, since, until));
        }
    }

    private static void Link(Node node, Node next)
    {
        node.Next = next;
        next.Previous = node;
    }

    // Where the lines of the node's two edges, moved in by the time, meet.
    private Vector2 GetPlace(Node node, float time)
    {
        Vector2 a = _normals[node.Before];
        Vector2 b = _normals[node.After];
        float across = PlanGeometry.Cross(a, b);
        if (MathF.Abs(across) < 1e-4f)
        {
            float gone = time - node.Since;
            return node.Start + (a * gone);
        }

        float first = _offsets[node.Before] + time;
        float second = _offsets[node.After] + time;
        float x = ((first * b.Y) - (second * a.Y)) / across;
        float y = ((second * a.X) - (first * b.X)) / across;
        return new Vector2(x, y);
    }

    private Vector2 GetMove(Node node)
    {
        Vector2 a = _normals[node.Before];
        Vector2 b = _normals[node.After];
        float across = PlanGeometry.Cross(a, b);
        if (MathF.Abs(across) < 1e-4f)
        {
            return a;
        }

        return new Vector2((b.Y - a.Y) / across, (a.X - b.X) / across);
    }

    // From the edge's second end along the arcs that name it back to its first.
    private bool WalkFace(int edge)
    {
        _faceStarts.Add(_facePoints.Count);
        _facePoints.Add(_starts[edge]);
        _faceDistances.Add(0);
        _facePoints.Add(_ends[edge]);
        _faceDistances.Add(0);
        _used.Clear();
        for (int i = 0; i < _arcs.Count; i++)
        {
            _used.Add(false);
        }

        Vector2 at = _ends[edge];
        for (int step = 0; step <= _arcs.Count; step++)
        {
            int nearest = -1;
            bool turned = false;
            float least = Joined * Joined;
            for (int i = 0; i < _arcs.Count; i++)
            {
                Arc arc = _arcs[i];
                if (_used[i] || (arc.Before != edge && arc.After != edge))
                {
                    continue;
                }

                float fromHere = Vector2.DistanceSquared(arc.From, at);
                float toHere = Vector2.DistanceSquared(arc.To, at);
                if (fromHere < least)
                {
                    least = fromHere;
                    nearest = i;
                    turned = false;
                }

                if (toHere < least)
                {
                    least = toHere;
                    nearest = i;
                    turned = true;
                }
            }

            if (nearest < 0)
            {
                return false;
            }

            _used[nearest] = true;
            Arc taken = _arcs[nearest];
            float distance = taken.Until;
            at = taken.To;
            if (turned)
            {
                at = taken.From;
                distance = taken.Since;
            }

            if (Vector2.DistanceSquared(at, _starts[edge]) < Joined * Joined)
            {
                return true;
            }

            _facePoints.Add(at);
            _faceDistances.Add(distance);
        }

        return false;
    }

    /// <summary>A corner of the moving front between two edges, from where and when it began.</summary>
    private sealed class Node
    {
        public readonly int Before;
        public readonly int After;
        public readonly Vector2 Start;
        public readonly float Since;
        public Node Next;
        public Node Previous;
        public Vector2 At;
        public Vector2 Moves;

        public Node(int before, int after, Vector2 start, float since)
        {
            Before = before;
            After = after;
            Start = start;
            Since = since;
            Next = this;
            Previous = this;
        }
    }

    /// <summary>The line a corner ran along between the faces of two edges, with its times.</summary>
    private readonly struct Arc
    {
        public readonly int Before;
        public readonly int After;
        public readonly Vector2 From;
        public readonly Vector2 To;
        public readonly float Since;
        public readonly float Until;

        public Arc(int before, int after, Vector2 from, Vector2 to, float since, float until)
        {
            Before = before;
            After = after;
            From = from;
            To = to;
            Since = since;
            Until = until;
        }
    }
}
