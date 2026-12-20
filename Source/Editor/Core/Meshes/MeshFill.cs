using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// Blender's Make Edge/Face (F, the contextual create) and Fill Holes on a solid, in Blender's order: one point on a hole's rim
/// fills the corner between its two rim edges and one rim edge the quad to the next rim edges, each leaving the far edge selected so
/// F again goes on round the hole; a hole whose rim is all selected is filled; selected faces that meet are joined into one; three
/// selected points or more make a face round their middle, wound as the faces beside it run. Two points would make an edge alone,
/// which a solid cannot hold, so they make nothing.
/// </summary>
public static class MeshFill
{
    /// <summary>The holes, each its rim's points in the order a face filling it runs; a rim that touches itself or another is left out.</summary>
    public static List<int[]> FindHoles(SolidMesh solid)
    {
        MeshTopology topology = new MeshTopology(solid);
        Dictionary<int, int> onward = new Dictionary<int, int>();
        HashSet<int> pinched = new HashSet<int>();
        GetHoleWays(solid, topology, onward, pinched);
        List<int[]> holes = new List<int[]>();
        HashSet<int> seen = new HashSet<int>();
        foreach (KeyValuePair<int, int> way in onward)
        {
            if (seen.Contains(way.Key))
            {
                continue;
            }

            List<int> rim = new List<int>();
            bool simple = true;
            int at = way.Key;
            do
            {
                seen.Add(at);
                rim.Add(at);
                int next;
                if (pinched.Contains(at) || !onward.TryGetValue(at, out next) || rim.Count > onward.Count)
                {
                    simple = false;
                    break;
                }

                at = next;
            }
            while (at != way.Key);

            if (simple && rim.Count >= 3)
            {
                holes.Add(rim.ToArray());
            }
        }

        return holes;
    }

    /// <summary>The solid with every hole filled by one face (Blender's Fill Holes), the new faces selected; null when it has none to fill.</summary>
    public static MeshResult? FillHoles(SolidMesh solid)
    {
        List<int[]> holes = FindHoles(solid);
        return AddFaces(solid, holes);
    }

    /// <summary>F on the selection; null, with why, when it makes nothing.</summary>
    public static MeshResult? Make(SolidMesh solid, MeshSelection selection, out string problem)
    {
        problem = string.Empty;
        IReadOnlySet<int> points = selection.Points;
        IReadOnlySet<SolidEdge> edges = selection.Edges;
        IReadOnlySet<int> faces = selection.Faces;
        MeshTopology topology = new MeshTopology(solid);
        if (faces.Count == 0 && edges.Count == 0 && points.Count == 1)
        {
            int point = -1;
            foreach (int only in points)
            {
                point = only;
            }

            MeshResult? corner = FillCorner(solid, topology, point);
            if (corner is not null)
            {
                return corner;
            }
        }

        if (faces.Count == 0 && edges.Count == 1 && points.Count == 2)
        {
            SolidEdge edge = new SolidEdge(0, 0);
            foreach (SolidEdge only in edges)
            {
                edge = only;
            }

            MeshResult? step = FillStep(solid, topology, edge);
            if (step is not null)
            {
                return step;
            }
        }

        if (faces.Count == 0 && edges.Count == 0 && points.Count == 2)
        {
            problem = "A solid holds no edge on its own; select three points or more to make a face.";
            return null;
        }

        MeshResult? rims = FillSelectedHoles(solid, edges);
        if (rims is not null)
        {
            return rims;
        }

        if (faces.Count > 0)
        {
            List<List<int>> regions = MeshJoin.GetRegions(solid, faces);
            List<int> joined = new List<int>();
            SolidMesh? merged = MeshJoin.Join(solid, regions, joined);
            if (merged is not null)
            {
                return new MeshResult(merged, joined);
            }
        }

        if (points.Count >= 3)
        {
            MeshResult? cloud = FillCloud(solid, points, out problem);
            if (cloud is not null || problem.Length > 0)
            {
                return cloud;
            }
        }

        problem = "Select a hole's rim, points round a gap, or faces that meet to make a face.";
        return null;
    }

    // Each rim edge runs one way in its face; a face filling the hole runs it back, so the hole goes on from the edge's end to its start.
    private static void GetHoleWays(SolidMesh solid, MeshTopology topology, Dictionary<int, int> onward, HashSet<int> pinched)
    {
        for (int face = 0; face < solid.Faces.Count; face++)
        {
            IReadOnlyList<int> corners = solid.Faces[face];
            for (int corner = 0; corner < corners.Count; corner++)
            {
                int from = corners[corner];
                int to = corners[(corner + 1) % corners.Count];
                SolidEdge side = SolidEdge.Of(from, to);
                if (!topology.IsBoundary(side))
                {
                    continue;
                }

                if (!onward.TryAdd(to, from))
                {
                    pinched.Add(to);
                }
            }
        }
    }

    // Blender's single point case: the point's two rim edges, which share no face, get the triangle between them.
    private static MeshResult? FillCorner(SolidMesh solid, MeshTopology topology, int point)
    {
        Dictionary<int, int> onward = new Dictionary<int, int>();
        HashSet<int> pinched = new HashSet<int>();
        GetHoleWays(solid, topology, onward, pinched);
        int after;
        if (pinched.Contains(point) || !onward.TryGetValue(point, out after))
        {
            return null;
        }

        int before = FindBefore(onward, point);
        if (before < 0 || before == after)
        {
            return null;
        }

        int[] triangle = new int[] { before, point, after };
        List<int[]> made = new List<int[]>();
        made.Add(triangle);
        MeshResult? result = AddFaces(solid, made);
        if (result is null)
        {
            return null;
        }

        List<SolidEdge> far = new List<SolidEdge>();
        far.Add(SolidEdge.Of(after, before));
        return new MeshResult(result.Solid, result.Faces) { Edges = far };
    }

    // Blender's single edge case: the rim edge and the rim edges on from each end get the quad between them, or the triangle when
    // those meet; the edge across from it stays selected for the next step, or the far point of a triangle.
    private static MeshResult? FillStep(SolidMesh solid, MeshTopology topology, SolidEdge edge)
    {
        if (!topology.IsBoundary(edge))
        {
            return null;
        }

        Dictionary<int, int> onward = new Dictionary<int, int>();
        HashSet<int> pinched = new HashSet<int>();
        GetHoleWays(solid, topology, onward, pinched);
        int start = edge.A;
        int end = edge.B;
        int check;
        if (!onward.TryGetValue(start, out check) || check != end)
        {
            start = edge.B;
            end = edge.A;
        }

        int beyond;
        if (pinched.Contains(start) || pinched.Contains(end) || !onward.TryGetValue(end, out beyond))
        {
            return null;
        }

        int before = FindBefore(onward, start);
        if (before < 0 || before == end || beyond == start)
        {
            return null;
        }

        List<int[]> made = new List<int[]>();
        if (before == beyond)
        {
            made.Add(new int[] { before, start, end });
        }
        else
        {
            made.Add(new int[] { before, start, end, beyond });
        }

        MeshResult? result = AddFaces(solid, made);
        if (result is null)
        {
            return null;
        }

        if (before == beyond)
        {
            HashSet<int> far = new HashSet<int>();
            far.Add(before);
            return new MeshResult(result.Solid, result.Faces) { Points = far };
        }

        List<SolidEdge> across = new List<SolidEdge>();
        across.Add(SolidEdge.Of(beyond, before));
        return new MeshResult(result.Solid, result.Faces) { Edges = across };
    }

    // Blender's edge net fill, as it falls out on a solid: every hole whose rim edges are all selected.
    private static MeshResult? FillSelectedHoles(SolidMesh solid, IReadOnlySet<SolidEdge> edges)
    {
        if (edges.Count < 3)
        {
            return null;
        }

        List<int[]> holes = FindHoles(solid);
        List<int[]> chosen = new List<int[]>();
        for (int index = 0; index < holes.Count; index++)
        {
            int[] rim = holes[index];
            bool all = true;
            for (int corner = 0; corner < rim.Length; corner++)
            {
                SolidEdge side = SolidEdge.Of(rim[corner], rim[(corner + 1) % rim.Length]);
                if (!edges.Contains(side))
                {
                    all = false;
                    break;
                }
            }

            if (all)
            {
                chosen.Add(rim);
            }
        }

        if (chosen.Count == 0)
        {
            return null;
        }

        return AddFaces(solid, chosen);
    }

    // Blender's fill of a cloud of points: sorted round their middle in their plane, wound so the edges it shares with faces run back
    // along them (or, beside none, so it faces away from the solid's middle).
    private static MeshResult? FillCloud(SolidMesh solid, IReadOnlySet<int> points, out string problem)
    {
        problem = string.Empty;
        int[] order = new int[points.Count];
        int count = 0;
        Vector3 middle = Vector3.Zero;
        foreach (int point in points)
        {
            order[count] = point;
            count++;
            middle += solid.Points[point];
        }

        middle /= count;
        Vector3 normal = GetCloudNormal(solid, order, middle);
        if (normal == Vector3.Zero)
        {
            problem = "The points lie on one line; a face needs them spread out.";
            return null;
        }

        SortRound(solid, order, middle, normal);
        HashSet<long> ways = GetWays(solid);
        int forward = 0;
        int backward = 0;
        for (int corner = 0; corner < order.Length; corner++)
        {
            int from = order[corner];
            int to = order[(corner + 1) % order.Length];
            long along = SolidEdge.KeyOf(from, to);
            long back = SolidEdge.KeyOf(to, from);
            if (ways.Contains(back))
            {
                forward++;
            }

            if (ways.Contains(along))
            {
                backward++;
            }
        }

        bool reverse = backward > forward;
        if (forward == 0 && backward == 0)
        {
            Vector3 centre = GetMiddle(solid);
            Vector3 outward = middle - centre;
            reverse = Vector3.Dot(normal, outward) < 0;
        }

        if (reverse)
        {
            Array.Reverse(order);
        }

        if (HasFace(solid, points))
        {
            problem = "Those points have a face already.";
            return null;
        }

        List<int[]> made = new List<int[]>();
        made.Add(order);
        MeshResult? result = AddFaces(solid, made);
        if (result is null)
        {
            problem = "That face would meet an edge that has a face on each side already.";
        }

        return result;
    }

    // Blender's normal of a cloud: across the point farthest from the middle and the one farthest off that line.
    private static Vector3 GetCloudNormal(SolidMesh solid, int[] order, Vector3 middle)
    {
        Vector3 far = Vector3.Zero;
        float farthest = -1;
        for (int index = 0; index < order.Length; index++)
        {
            Vector3 away = solid.Points[order[index]] - middle;
            float distance = away.LengthSquared();
            if (distance > farthest)
            {
                farthest = distance;
                far = away;
            }
        }

        Vector3 normal = Vector3.Zero;
        float largest = 0;
        for (int index = 0; index < order.Length; index++)
        {
            Vector3 away = solid.Points[order[index]] - middle;
            Vector3 across = Vector3.Cross(far, away);
            float size = across.LengthSquared();
            if (size > largest)
            {
                largest = size;
                normal = across;
            }
        }

        if (largest < 1e-14f)
        {
            return Vector3.Zero;
        }

        return Vector3.Normalize(normal);
    }

    // Orders the points by their angle round the normal, counter-clockwise seen from where it points.
    private static void SortRound(SolidMesh solid, int[] order, Vector3 middle, Vector3 normal)
    {
        Vector3 first = solid.Points[order[0]] - middle;
        Vector3 flat = first - (normal * Vector3.Dot(first, normal));
        if (flat.LengthSquared() < 1e-14f)
        {
            flat = solid.Points[order[1]] - middle;
            flat -= normal * Vector3.Dot(flat, normal);
        }

        Vector3 right = Vector3.Normalize(flat);
        Vector3 up = Vector3.Cross(normal, right);
        float[] angles = new float[order.Length];
        for (int index = 0; index < order.Length; index++)
        {
            Vector3 away = solid.Points[order[index]] - middle;
            float x = Vector3.Dot(away, right);
            float y = Vector3.Dot(away, up);
            angles[index] = MathF.Atan2(y, x);
        }

        Array.Sort(angles, order);
    }

    private static HashSet<long> GetWays(SolidMesh solid)
    {
        HashSet<long> ways = new HashSet<long>();
        for (int face = 0; face < solid.Faces.Count; face++)
        {
            IReadOnlyList<int> corners = solid.Faces[face];
            for (int corner = 0; corner < corners.Count; corner++)
            {
                int next = corners[(corner + 1) % corners.Count];
                ways.Add(SolidEdge.KeyOf(corners[corner], next));
            }
        }

        return ways;
    }

    private static Vector3 GetMiddle(SolidMesh solid)
    {
        Vector3 sum = Vector3.Zero;
        for (int point = 0; point < solid.Points.Count; point++)
        {
            sum += solid.Points[point];
        }

        return sum / solid.Points.Count;
    }

    private static bool HasFace(SolidMesh solid, IReadOnlySet<int> points)
    {
        for (int face = 0; face < solid.Faces.Count; face++)
        {
            IReadOnlyList<int> corners = solid.Faces[face];
            if (corners.Count != points.Count)
            {
                continue;
            }

            bool same = true;
            for (int corner = 0; corner < corners.Count; corner++)
            {
                if (!points.Contains(corners[corner]))
                {
                    same = false;
                    break;
                }
            }

            if (same)
            {
                return true;
            }
        }

        return false;
    }

    // The point the hole comes to this one from.
    private static int FindBefore(Dictionary<int, int> onward, int point)
    {
        foreach (KeyValuePair<int, int> way in onward)
        {
            if (way.Value == point)
            {
                return way.Key;
            }
        }

        return -1;
    }

    // The solid with the faces added and selected; null when there are none or one would run an edge the same way as a face there.
    private static MeshResult? AddFaces(SolidMesh solid, List<int[]> added)
    {
        if (added.Count == 0)
        {
            return null;
        }

        List<IReadOnlyList<int>> faces = new List<IReadOnlyList<int>>();
        for (int face = 0; face < solid.Faces.Count; face++)
        {
            faces.Add(solid.Faces[face]);
        }

        List<int> newFaces = new List<int>();
        for (int index = 0; index < added.Count; index++)
        {
            newFaces.Add(faces.Count);
            faces.Add(added[index]);
        }

        int cornerCount = 0;
        for (int face = 0; face < faces.Count; face++)
        {
            cornerCount += faces[face].Count;
        }

        Vector3[] points = new Vector3[solid.Points.Count];
        for (int point = 0; point < points.Length; point++)
        {
            points[point] = solid.Points[point];
        }

        int[] corners = new int[cornerCount];
        int[] sizes = new int[faces.Count];
        int at = 0;
        for (int face = 0; face < faces.Count; face++)
        {
            IReadOnlyList<int> list = faces[face];
            sizes[face] = list.Count;
            for (int corner = 0; corner < list.Count; corner++)
            {
                corners[at] = list[corner];
                at++;
            }
        }

        Solid? made;
        string problem;
        if (!Solid.TryCreateOpen(points, corners, sizes, out made, out problem) || made is null)
        {
            return null;
        }

        SolidMesh result = new SolidMesh(made);
        return new MeshResult(result, newFaces);
    }
}
