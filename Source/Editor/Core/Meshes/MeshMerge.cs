using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// Blender's Merge (M) on a solid's points, each step as Blender's operators take it, welded by <see cref="MeshWeld"/>: At Center
/// joins the selected points at their middle and At First or At Last where that point is (pointmerge); Collapse joins each run of
/// selected edges at its own middle (collapse); By Distance joins the selected points that lie within a distance of each other
/// (remove_doubles: each point in turn takes the points near it that nothing took yet, a pair keeps its lower number and a larger
/// group the point nearest its middle, moved to that middle unless told not to; with Unselected the selected points also go onto
/// the nearest unselected one near them, which stays). Each gives the solid with the joined points selected, or null when nothing
/// joins or no closed solid is left.
/// </summary>
public static class MeshMerge
{
    /// <summary>Blender's merge distance: a tenth of a millimetre.</summary>
    public const float DefaultDistance = 0.0001f;

    public static MeshResult? AtCenter(SolidMesh solid, IReadOnlySet<int> points)
    {
        if (points.Count < 2)
        {
            return null;
        }

        int survivor = int.MaxValue;
        Vector3 sum = Vector3.Zero;
        foreach (int point in points)
        {
            survivor = Math.Min(survivor, point);
            sum += solid.Points[point];
        }

        Vector3 middle = sum / points.Count;
        return JoinAll(solid, points, survivor, middle);
    }

    /// <summary>Joins the points where one of them is: Blender's At First and At Last, with the first or last point clicked.</summary>
    public static MeshResult? AtPoint(SolidMesh solid, IReadOnlySet<int> points, int survivor)
    {
        if (points.Count < 2 || !points.Contains(survivor))
        {
            return null;
        }

        Vector3 place = solid.Points[survivor];
        return JoinAll(solid, points, survivor, place);
    }

    /// <summary>
    /// Joins each run of edges that share points at its middle: the mean of every edge's two ends, as Blender's collapse takes it.
    /// </summary>
    public static MeshResult? Collapse(SolidMesh solid, IReadOnlySet<SolidEdge> edges)
    {
        int count = solid.Points.Count;
        int[] run = new int[count];
        for (int point = 0; point < count; point++)
        {
            run[point] = point;
        }

        foreach (SolidEdge edge in edges)
        {
            int first = FindRun(run, edge.A);
            int second = FindRun(run, edge.B);
            int lower = Math.Min(first, second);
            int higher = Math.Max(first, second);
            run[higher] = lower;
        }

        Vector3[] sums = new Vector3[count];
        int[] ends = new int[count];
        foreach (SolidEdge edge in edges)
        {
            int root = FindRun(run, edge.A);
            sums[root] += solid.Points[edge.A] + solid.Points[edge.B];
            ends[root] += 2;
        }

        if (edges.Count == 0)
        {
            return null;
        }

        int[] target = CreateTargets(count);
        Vector3[] placed = CopyPoints(solid);
        HashSet<int> joined = new HashSet<int>();
        foreach (SolidEdge edge in edges)
        {
            int root = FindRun(run, edge.A);
            target[edge.A] = root;
            target[edge.B] = root;
            placed[root] = sums[root] / ends[root];
            joined.Add(edge.A);
            joined.Add(edge.B);
        }

        return MeshWeld.Weld(solid, target, placed, joined);
    }

    /// <summary>
    /// Joins the selected points within the distance of each other, Blender's Merge by Distance; the hidden points take no part.
    /// </summary>
    /// <param name="unselected">Whether the selected points also go onto unselected ones near them, which stay where they are.</param>
    /// <param name="centroid">Whether each joined point moves to the middle of those it joined, else stays where it was.</param>
    public static MeshResult? ByDistance(SolidMesh solid, IReadOnlySet<int> points, IReadOnlySet<int> hidden, float distance, bool unselected, bool centroid)
    {
        int count = solid.Points.Count;
        if (distance < 0 || points.Count == 0)
        {
            return null;
        }

        bool[] taking = new bool[count];
        int[] duplicate = new int[count];
        float[] apart = new float[count];
        bool hasKept = false;
        for (int point = 0; point < count; point++)
        {
            duplicate[point] = -1;
            if (hidden.Contains(point))
            {
                continue;
            }

            bool selected = points.Contains(point);
            taking[point] = selected || unselected;
            if (unselected && !selected)
            {
                duplicate[point] = point;
                hasKept = true;
            }
        }

        bool found = false;
        if (hasKept)
        {
            found = JoinOntoKept(solid, taking, duplicate, apart, distance);
        }

        bool clustered = JoinClusters(solid, taking, duplicate, distance);
        if (!found && !clustered)
        {
            return null;
        }

        int[] target = CreateTargets(count);
        for (int point = 0; point < count; point++)
        {
            if (duplicate[point] >= 0)
            {
                target[point] = duplicate[point];
            }
        }

        Vector3[] placed = CopyPoints(solid);
        if (centroid)
        {
            PlaceAtMiddles(solid, target, placed);
        }

        return MeshWeld.Weld(solid, target, placed, points);
    }

    // Blender's first pass: each kept point takes the points near it that no kept point nearer took.
    private static bool JoinOntoKept(SolidMesh solid, bool[] taking, int[] duplicate, float[] apart, float distance)
    {
        bool found = false;
        int count = solid.Points.Count;
        for (int kept = 0; kept < count; kept++)
        {
            if (!taking[kept] || duplicate[kept] != kept)
            {
                continue;
            }

            for (int other = 0; other < count; other++)
            {
                if (other == kept || !taking[other])
                {
                    continue;
                }

                float gap = Vector3.Distance(solid.Points[kept], solid.Points[other]);
                if (gap > distance)
                {
                    continue;
                }

                int current = duplicate[other];
                if (current == -1)
                {
                    duplicate[other] = kept;
                    apart[other] = gap;
                    found = true;
                }
                else if (current != other && (gap < apart[other] || (gap == apart[other] && kept < current)))
                {
                    duplicate[other] = kept;
                    apart[other] = gap;
                }
            }
        }

        return found;
    }

    // Blender's second pass: each point nothing took yet takes the others near it that nothing took; the group keeps its centre.
    private static bool JoinClusters(SolidMesh solid, bool[] taking, int[] duplicate, float distance)
    {
        bool found = false;
        int count = solid.Points.Count;
        List<int> cluster = new List<int>();
        for (int point = 0; point < count; point++)
        {
            if (!taking[point] || duplicate[point] != -1)
            {
                continue;
            }

            cluster.Clear();
            for (int other = 0; other < count; other++)
            {
                if (other == point || !taking[other] || duplicate[other] != -1)
                {
                    continue;
                }

                float gap = Vector3.Distance(solid.Points[point], solid.Points[other]);
                if (gap <= distance)
                {
                    cluster.Add(other);
                }
            }

            if (cluster.Count == 0)
            {
                continue;
            }

            found = true;
            cluster.Add(point);
            int survivor = PickCentral(solid, cluster);
            for (int index = 0; index < cluster.Count; index++)
            {
                duplicate[cluster[index]] = survivor;
            }
        }

        return found;
    }

    /// <summary>The point a group keeps: of two the lower number, of more the one nearest their middle, the lower number on a tie.</summary>
    private static int PickCentral(SolidMesh solid, List<int> cluster)
    {
        if (cluster.Count == 2)
        {
            return Math.Min(cluster[0], cluster[1]);
        }

        Vector3 sum = Vector3.Zero;
        for (int index = 0; index < cluster.Count; index++)
        {
            sum += solid.Points[cluster[index]];
        }

        Vector3 middle = sum / cluster.Count;
        int best = cluster[cluster.Count - 1];
        float bestSquared = Vector3.DistanceSquared(middle, solid.Points[best]);
        for (int index = 0; index < cluster.Count - 1; index++)
        {
            int candidate = cluster[index];
            float squared = Vector3.DistanceSquared(middle, solid.Points[candidate]);
            if (squared < bestSquared || (squared == bestSquared && candidate < best))
            {
                best = candidate;
                bestSquared = squared;
            }
        }

        return best;
    }

    /// <summary>Puts each point that others joined at the middle of them all, itself counted.</summary>
    private static void PlaceAtMiddles(SolidMesh solid, int[] target, Vector3[] placed)
    {
        int count = solid.Points.Count;
        Vector3[] sums = new Vector3[count];
        int[] members = new int[count];
        for (int point = 0; point < count; point++)
        {
            int into = target[point];
            if (into == point)
            {
                continue;
            }

            sums[into] += solid.Points[point];
            members[into]++;
        }

        for (int point = 0; point < count; point++)
        {
            if (members[point] == 0)
            {
                continue;
            }

            Vector3 sum = sums[point] + solid.Points[point];
            placed[point] = sum / (members[point] + 1);
        }
    }

    private static MeshResult? JoinAll(SolidMesh solid, IReadOnlySet<int> points, int survivor, Vector3 place)
    {
        int[] target = CreateTargets(solid.Points.Count);
        foreach (int point in points)
        {
            target[point] = survivor;
        }

        Vector3[] placed = CopyPoints(solid);
        placed[survivor] = place;
        return MeshWeld.Weld(solid, target, placed, points);
    }

    private static int FindRun(int[] run, int point)
    {
        int root = point;
        while (run[root] != root)
        {
            root = run[root];
        }

        return root;
    }

    private static int[] CreateTargets(int count)
    {
        int[] target = new int[count];
        for (int point = 0; point < count; point++)
        {
            target[point] = point;
        }

        return target;
    }

    private static Vector3[] CopyPoints(SolidMesh solid)
    {
        Vector3[] placed = new Vector3[solid.Points.Count];
        for (int point = 0; point < placed.Length; point++)
        {
            placed[point] = solid.Points[point];
        }

        return placed;
    }
}
