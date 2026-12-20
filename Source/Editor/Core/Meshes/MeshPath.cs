using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// The walks over a solid that Blender's picking selections take: the shortest path between two points, edges or faces (Ctrl+click,
/// as Blender's Pick Shortest Path, by length: points along edges, edges through their shared points, faces across their edges, each
/// from middle to middle), and the points linked to one by edges (L and Ctrl+L, as Select Linked with no delimit). Hidden parts are
/// not crossed.
/// </summary>
public static class MeshPath
{
    /// <summary>The points from one to the other along the shortest way over edges, both ends included; null when no way joins them.</summary>
    public static List<int>? FindPoints(SolidMesh solid, MeshTopology topology, int from, int to, IReadOnlySet<int> hidden)
    {
        int count = solid.Points.Count;
        List<int>[] next = CreateLists<int>(count);
        List<float>[] costs = CreateLists<float>(count);
        IReadOnlyList<SolidEdge> edges = topology.Edges;
        for (int index = 0; index < edges.Count; index++)
        {
            SolidEdge edge = edges[index];
            float length = Vector3.Distance(solid.Points[edge.A], solid.Points[edge.B]);
            next[edge.A].Add(edge.B);
            costs[edge.A].Add(length);
            next[edge.B].Add(edge.A);
            costs[edge.B].Add(length);
        }

        bool[] blocked = new bool[count];
        foreach (int point in hidden)
        {
            blocked[point] = true;
        }

        return FindShortest(next, costs, blocked, from, to);
    }

    /// <summary>The edges from one to the other along the shortest way through shared points, both ends included; null when no way joins them.</summary>
    public static List<SolidEdge>? FindEdges(SolidMesh solid, MeshTopology topology, SolidEdge from, SolidEdge to, IReadOnlySet<SolidEdge> hidden)
    {
        IReadOnlyList<SolidEdge> edges = topology.Edges;
        Dictionary<SolidEdge, int> numbers = new Dictionary<SolidEdge, int>();
        for (int index = 0; index < edges.Count; index++)
        {
            numbers[edges[index]] = index;
        }

        int start;
        int end;
        if (!numbers.TryGetValue(from, out start) || !numbers.TryGetValue(to, out end))
        {
            return null;
        }

        List<int>[] next = CreateLists<int>(edges.Count);
        List<float>[] costs = CreateLists<float>(edges.Count);
        bool[] blocked = new bool[edges.Count];
        for (int index = 0; index < edges.Count; index++)
        {
            SolidEdge edge = edges[index];
            blocked[index] = hidden.Contains(edge);
            Vector3 middle = GetMiddle(solid, edge);
            AddEdgesAt(solid, topology, numbers, edge.A, index, middle, next[index], costs[index]);
            AddEdgesAt(solid, topology, numbers, edge.B, index, middle, next[index], costs[index]);
        }

        List<int>? path = FindShortest(next, costs, blocked, start, end);
        if (path is null)
        {
            return null;
        }

        List<SolidEdge> found = new List<SolidEdge>(path.Count);
        for (int step = 0; step < path.Count; step++)
        {
            found.Add(edges[path[step]]);
        }

        return found;
    }

    /// <summary>The faces from one to the other along the shortest way across edges, both ends included; null when no way joins them.</summary>
    public static List<int>? FindFaces(SolidMesh solid, MeshTopology topology, int from, int to, IReadOnlySet<int> hidden)
    {
        int count = solid.Faces.Count;
        Vector3[] middles = new Vector3[count];
        for (int face = 0; face < count; face++)
        {
            middles[face] = GetMiddle(solid, face);
        }

        List<int>[] next = CreateLists<int>(count);
        List<float>[] costs = CreateLists<float>(count);
        IReadOnlyList<SolidEdge> edges = topology.Edges;
        for (int index = 0; index < edges.Count; index++)
        {
            SolidEdge edge = edges[index];
            int along = topology.GetAlong(edge);
            int back = topology.GetBack(edge);
            if (along < 0 || back < 0)
            {
                continue;
            }

            Vector3 middle = GetMiddle(solid, edge);
            float cost = Vector3.Distance(middles[along], middle) + Vector3.Distance(middle, middles[back]);
            next[along].Add(back);
            costs[along].Add(cost);
            next[back].Add(along);
            costs[back].Add(cost);
        }

        bool[] blocked = new bool[count];
        foreach (int face in hidden)
        {
            blocked[face] = true;
        }

        return FindShortest(next, costs, blocked, from, to);
    }

    /// <summary>The points joined to the given one by edges that are not hidden, the point itself included.</summary>
    public static HashSet<int> GetLinked(MeshTopology topology, int point, IReadOnlySet<SolidEdge> hidden)
    {
        HashSet<int> linked = new HashSet<int>();
        Stack<int> waiting = new Stack<int>();
        linked.Add(point);
        waiting.Push(point);
        while (waiting.Count > 0)
        {
            int at = waiting.Pop();
            List<SolidEdge> edges = topology.GetPointEdges(at);
            for (int index = 0; index < edges.Count; index++)
            {
                SolidEdge edge = edges[index];
                if (hidden.Contains(edge))
                {
                    continue;
                }

                int other = edge.GetOther(at);
                if (linked.Add(other))
                {
                    waiting.Push(other);
                }
            }
        }

        return linked;
    }

    // The edges through the point, beside the one numbered, each costing the way from the edge's middle through the point to theirs.
    private static void AddEdgesAt(SolidMesh solid, MeshTopology topology, Dictionary<SolidEdge, int> numbers, int point, int index, Vector3 middle, List<int> next, List<float> costs)
    {
        Vector3 place = solid.Points[point];
        float toPoint = Vector3.Distance(middle, place);
        List<SolidEdge> around = topology.GetPointEdges(point);
        for (int other = 0; other < around.Count; other++)
        {
            int number = numbers[around[other]];
            if (number == index)
            {
                continue;
            }

            Vector3 otherMiddle = GetMiddle(solid, around[other]);
            float cost = toPoint + Vector3.Distance(place, otherMiddle);
            next.Add(number);
            costs.Add(cost);
        }
    }

    // Dijkstra's search over numbered nodes; the path from start to end, or null when the end is not reached.
    private static List<int>? FindShortest(List<int>[] next, List<float>[] costs, bool[] blocked, int start, int end)
    {
        if (start < 0 || end < 0 || start >= next.Length || end >= next.Length || blocked[start] || blocked[end])
        {
            return null;
        }

        float[] distances = new float[next.Length];
        int[] previous = new int[next.Length];
        bool[] done = new bool[next.Length];
        for (int node = 0; node < next.Length; node++)
        {
            distances[node] = float.MaxValue;
            previous[node] = -1;
        }

        PriorityQueue<int, float> queue = new PriorityQueue<int, float>();
        distances[start] = 0;
        queue.Enqueue(start, 0);
        while (queue.Count > 0)
        {
            int at = queue.Dequeue();
            if (done[at])
            {
                continue;
            }

            done[at] = true;
            if (at == end)
            {
                break;
            }

            List<int> onward = next[at];
            List<float> onwardCosts = costs[at];
            for (int index = 0; index < onward.Count; index++)
            {
                int to = onward[index];
                if (blocked[to] || done[to])
                {
                    continue;
                }

                float distance = distances[at] + onwardCosts[index];
                if (distance < distances[to])
                {
                    distances[to] = distance;
                    previous[to] = at;
                    queue.Enqueue(to, distance);
                }
            }
        }

        if (!done[end])
        {
            return null;
        }

        List<int> path = new List<int>();
        for (int node = end; node >= 0; node = previous[node])
        {
            path.Add(node);
        }

        path.Reverse();
        return path;
    }

    private static List<T>[] CreateLists<T>(int count)
    {
        List<T>[] lists = new List<T>[count];
        for (int index = 0; index < count; index++)
        {
            lists[index] = new List<T>();
        }

        return lists;
    }

    private static Vector3 GetMiddle(SolidMesh solid, SolidEdge edge)
    {
        Vector3 a = solid.Points[edge.A];
        Vector3 b = solid.Points[edge.B];
        return (a + b) * 0.5f;
    }

    private static Vector3 GetMiddle(SolidMesh solid, int face)
    {
        IReadOnlyList<int> corners = solid.Faces[face];
        Vector3 sum = Vector3.Zero;
        for (int corner = 0; corner < corners.Count; corner++)
        {
            sum += solid.Points[corners[corner]];
        }

        return sum / corners.Count;
    }
}
