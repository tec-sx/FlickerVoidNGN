using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// Blender's dissolves on a solid, each joining faces across edges as BM_faces_join_pair does, one edge after another: Points joins
/// every face round each selected point into one, the point going with them, and a point left between two edges is taken out of its
/// faces (dissolve_verts); Edges joins the two faces of each selected edge and takes out the edges' ends left between two edges,
/// unless such an end sits on a face beside none of the edges (dissolve_edges with Dissolve Vertices); Faces joins the selected faces
/// that meet into one (dissolve_faces); Limited joins, flattest first, the faces of the selected edges that lie within 5° of each
/// other and takes out selected points left on a straight line (dissolve_limited); Edge Loops is Edges taking out every end left
/// between two edges, the faces it joined selected (delete_edgeloop). Each gives the solid, or null when nothing changes or a closed
/// solid would open.
/// </summary>
public static class MeshDissolve
{
    /// <summary>Blender's Limited Dissolve angle.</summary>
    public const float LimitedAngle = 5 * MathF.PI / 180;

    public static MeshResult? Points(SolidMesh solid, IReadOnlySet<int> points)
    {
        Work work = new Work(solid);
        List<int> joined = new List<int>();
        foreach (int point in points)
        {
            if (work.CountEdges(point) == 2)
            {
                continue;
            }

            JoinRound(work, point);
        }

        foreach (int point in points)
        {
            work.TakeOutBetweenTwo(point);
        }

        return work.Finish(solid, joined);
    }

    public static MeshResult? Edges(SolidMesh solid, IReadOnlySet<SolidEdge> edges)
    {
        return DissolveEdges(solid, edges, false);
    }

    public static MeshResult? EdgeLoops(SolidMesh solid, IReadOnlySet<SolidEdge> edges)
    {
        return DissolveEdges(solid, edges, true);
    }

    public static MeshResult? Faces(SolidMesh solid, IReadOnlySet<int> faces)
    {
        List<List<int>> regions = MeshJoin.GetRegions(solid, faces);
        List<int> joined = new List<int>();
        SolidMesh? result = MeshJoin.Join(solid, regions, joined);
        if (result is null)
        {
            return null;
        }

        return new MeshResult(result, joined);
    }

    public static MeshResult? Limited(SolidMesh solid, IReadOnlySet<int> points, IReadOnlySet<SolidEdge> edges, float angle)
    {
        Work work = new Work(solid);
        List<int> joined = new List<int>();
        while (true)
        {
            float flattest = angle;
            int bestA = -1;
            int bestB = -1;
            foreach (SolidEdge edge in edges)
            {
                int along = work.FindFace(edge.A, edge.B);
                int back = work.FindFace(edge.B, edge.A);
                if (along < 0 || back < 0 || along == back)
                {
                    continue;
                }

                Vector3 first = work.GetNormal(along);
                Vector3 second = work.GetNormal(back);
                float cosine = Math.Clamp(Vector3.Dot(first, second), -1, 1);
                float between = MathF.Acos(cosine);
                if (between < flattest)
                {
                    flattest = between;
                    bestA = along;
                    bestB = back;
                }
            }

            if (bestA < 0 || !work.Join(bestA, bestB))
            {
                break;
            }
        }

        foreach (int point in points)
        {
            if (work.IsStraight(point, angle))
            {
                work.TakeOutBetweenTwo(point);
            }
        }

        return work.Finish(solid, joined);
    }

    // Joins the faces round the point across each of its edges with a different face on each side, until one face is left round it.
    private static void JoinRound(Work work, int point)
    {
        bool joining = true;
        while (joining)
        {
            joining = false;
            List<int> around = work.GetNeighbours(point);
            for (int index = 0; index < around.Count; index++)
            {
                int other = around[index];
                int along = work.FindFace(point, other);
                int back = work.FindFace(other, point);
                if (along >= 0 && back >= 0 && along != back && work.Join(along, back))
                {
                    joining = true;
                    break;
                }
            }
        }
    }

    private static MeshResult? DissolveEdges(SolidMesh solid, IReadOnlySet<SolidEdge> edges, bool everyEnd)
    {
        Work work = new Work(solid);
        HashSet<int> ends = new HashSet<int>();
        foreach (SolidEdge edge in edges)
        {
            int[] both = new int[] { edge.A, edge.B };
            for (int index = 0; index < both.Length; index++)
            {
                int end = both[index];
                int selected = CountSelected(work, end, edges);
                if (!everyEnd && selected != 1 && TouchesUnselected(work, end, edges))
                {
                    continue;
                }

                ends.Add(end);
            }
        }

        HashSet<int> tagged = new HashSet<int>();
        foreach (SolidEdge edge in edges)
        {
            int along = work.FindFace(edge.A, edge.B);
            int back = work.FindFace(edge.B, edge.A);
            if (along >= 0)
            {
                tagged.Add(along);
            }

            if (back >= 0)
            {
                tagged.Add(back);
            }

            if (along >= 0 && back >= 0 && along != back)
            {
                int kept = Math.Min(along, back);
                if (work.Join(along, back))
                {
                    tagged.Add(kept);
                }
            }
        }

        foreach (int end in ends)
        {
            work.TakeOutBetweenTwo(end);
        }

        List<int> joined = new List<int>();
        if (everyEnd)
        {
            foreach (int face in tagged)
            {
                joined.Add(face);
            }
        }

        return work.Finish(solid, joined);
    }

    private static int CountSelected(Work work, int point, IReadOnlySet<SolidEdge> edges)
    {
        List<int> around = work.GetNeighbours(point);
        int count = 0;
        for (int index = 0; index < around.Count; index++)
        {
            SolidEdge edge = SolidEdge.Of(point, around[index]);
            if (edges.Contains(edge))
            {
                count++;
            }
        }

        return count;
    }

    // Whether a face has a corner at the point whose two edges are both unselected.
    private static bool TouchesUnselected(Work work, int point, IReadOnlySet<SolidEdge> edges)
    {
        for (int face = 0; face < work.Faces.Count; face++)
        {
            int[]? corners = work.Faces[face];
            if (corners is null)
            {
                continue;
            }

            for (int corner = 0; corner < corners.Length; corner++)
            {
                if (corners[corner] != point)
                {
                    continue;
                }

                int before = corners[(corner + corners.Length - 1) % corners.Length];
                int after = corners[(corner + 1) % corners.Length];
                SolidEdge into = SolidEdge.Of(before, point);
                SolidEdge onward = SolidEdge.Of(point, after);
                if (!edges.Contains(into) && !edges.Contains(onward))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The faces being dissolved, with the points kept in place until the end; a face joined into another is null.</summary>
    private sealed class Work
    {
        private readonly IReadOnlyList<Vector3> _points;
        private readonly bool[] _wasOnFace;

        public Work(SolidMesh solid)
        {
            _points = solid.Points;
            Faces = new List<int[]?>();
            _wasOnFace = new bool[solid.Points.Count];
            for (int face = 0; face < solid.Faces.Count; face++)
            {
                IReadOnlyList<int> corners = solid.Faces[face];
                int[] copy = new int[corners.Count];
                for (int corner = 0; corner < copy.Length; corner++)
                {
                    copy[corner] = corners[corner];
                    _wasOnFace[copy[corner]] = true;
                }

                Faces.Add(copy);
            }
        }

        public List<int[]?> Faces { get; }

        public bool Changed { get; private set; }

        /// <summary>The face running from one point straight to the other, or -1.</summary>
        public int FindFace(int from, int to)
        {
            for (int face = 0; face < Faces.Count; face++)
            {
                int[]? corners = Faces[face];
                if (corners is null)
                {
                    continue;
                }

                for (int corner = 0; corner < corners.Length; corner++)
                {
                    if (corners[corner] == from && corners[(corner + 1) % corners.Length] == to)
                    {
                        return face;
                    }
                }
            }

            return -1;
        }

        /// <summary>The points joined to this one by an edge.</summary>
        public List<int> GetNeighbours(int point)
        {
            List<int> around = new List<int>();
            for (int face = 0; face < Faces.Count; face++)
            {
                int[]? corners = Faces[face];
                if (corners is null)
                {
                    continue;
                }

                for (int corner = 0; corner < corners.Length; corner++)
                {
                    if (corners[corner] != point)
                    {
                        continue;
                    }

                    int before = corners[(corner + corners.Length - 1) % corners.Length];
                    int after = corners[(corner + 1) % corners.Length];
                    if (!around.Contains(before))
                    {
                        around.Add(before);
                    }

                    if (!around.Contains(after))
                    {
                        around.Add(after);
                    }
                }
            }

            return around;
        }

        public int CountEdges(int point)
        {
            List<int> around = GetNeighbours(point);
            return around.Count;
        }

        /// <summary>Joins the second face into the first round their shared rim (BM_faces_join_pair); false when that is not one loop.</summary>
        public bool Join(int first, int second)
        {
            List<int> pair = new List<int>();
            pair.Add(first);
            pair.Add(second);
            int[]? rim = GetRim(pair);
            if (rim is null)
            {
                return false;
            }

            int kept = Math.Min(first, second);
            int gone = Math.Max(first, second);
            Faces[kept] = rim;
            Faces[gone] = null;
            Changed = true;
            return true;
        }

        /// <summary>Takes a point between exactly two edges out of its faces, which keep three corners at least (bm_vert_collapse_edge).</summary>
        public void TakeOutBetweenTwo(int point)
        {
            if (CountEdges(point) != 2)
            {
                return;
            }

            for (int face = 0; face < Faces.Count; face++)
            {
                int[]? corners = Faces[face];
                if (corners is not null && Array.IndexOf(corners, point) >= 0 && corners.Length <= 3)
                {
                    return;
                }
            }

            for (int face = 0; face < Faces.Count; face++)
            {
                int[]? corners = Faces[face];
                if (corners is null || Array.IndexOf(corners, point) < 0)
                {
                    continue;
                }

                int[] fewer = new int[corners.Length - 1];
                int at = 0;
                for (int corner = 0; corner < corners.Length; corner++)
                {
                    if (corners[corner] != point)
                    {
                        fewer[at] = corners[corner];
                        at++;
                    }
                }

                Faces[face] = fewer;
                Changed = true;
            }
        }

        /// <summary>Whether the point lies between two edges that run on within the angle of a straight line, away from any hole.</summary>
        public bool IsStraight(int point, float angle)
        {
            List<int> around = GetNeighbours(point);
            if (around.Count != 2)
            {
                return false;
            }

            for (int index = 0; index < around.Count; index++)
            {
                int along = FindFace(point, around[index]);
                int back = FindFace(around[index], point);
                if (along < 0 || back < 0)
                {
                    return false;
                }
            }

            Vector3 here = _points[point];
            Vector3 toFirst = _points[around[0]] - here;
            Vector3 toSecond = _points[around[1]] - here;
            if (toFirst.LengthSquared() < 1e-14f || toSecond.LengthSquared() < 1e-14f)
            {
                return false;
            }

            Vector3 first = Vector3.Normalize(toFirst);
            Vector3 second = Vector3.Normalize(toSecond);
            float cosine = Math.Clamp(Vector3.Dot(first, second), -1, 1);
            float bend = MathF.PI - MathF.Acos(cosine);
            return bend < angle;
        }

        public Vector3 GetNormal(int face)
        {
            int[] corners = Faces[face]!;
            Vector3 sum = Vector3.Zero;
            for (int corner = 0; corner < corners.Length; corner++)
            {
                Vector3 current = _points[corners[corner]];
                Vector3 next = _points[corners[(corner + 1) % corners.Length]];
                sum.X += (current.Y - next.Y) * (current.Z + next.Z);
                sum.Y += (current.Z - next.Z) * (current.X + next.X);
                sum.Z += (current.X - next.X) * (current.Y + next.Y);
            }

            if (sum.LengthSquared() < 1e-24f)
            {
                return Vector3.UnitY;
            }

            return Vector3.Normalize(sum);
        }

        /// <summary>
        /// The solid of the faces left, the points that were on a face and are on none now taken away, and the faces of
        /// <paramref name="select"/> (numbers among the faces as worked) in it; null when nothing changed or a closed solid opened.
        /// </summary>
        public MeshResult? Finish(SolidMesh solid, List<int> select)
        {
            if (!Changed)
            {
                return null;
            }

            bool[] used = new bool[_points.Count];
            for (int face = 0; face < Faces.Count; face++)
            {
                int[]? corners = Faces[face];
                if (corners is null)
                {
                    continue;
                }

                for (int corner = 0; corner < corners.Length; corner++)
                {
                    used[corners[corner]] = true;
                }
            }

            int[] number = new int[_points.Count];
            List<Vector3> kept = new List<Vector3>();
            for (int point = 0; point < number.Length; point++)
            {
                number[point] = -1;
                if (used[point] || !_wasOnFace[point])
                {
                    number[point] = kept.Count;
                    kept.Add(_points[point]);
                }
            }

            int[] faceNumber = new int[Faces.Count];
            List<IReadOnlyList<int>> faces = new List<IReadOnlyList<int>>();
            for (int face = 0; face < Faces.Count; face++)
            {
                faceNumber[face] = -1;
                int[]? corners = Faces[face];
                if (corners is null)
                {
                    continue;
                }

                int[] renumbered = new int[corners.Length];
                for (int corner = 0; corner < corners.Length; corner++)
                {
                    renumbered[corner] = number[corners[corner]];
                }

                faceNumber[face] = faces.Count;
                faces.Add(renumbered);
            }

            SolidMesh? result = TryMake(kept, faces);
            if (result is null || (solid.IsClosed && !result.IsClosed))
            {
                return null;
            }

            List<int> selected = new List<int>();
            for (int index = 0; index < select.Count; index++)
            {
                int face = select[index];
                if (face < faceNumber.Length && faceNumber[face] >= 0)
                {
                    selected.Add(faceNumber[face]);
                }
            }

            return new MeshResult(result, selected);
        }

        private int[]? GetRim(List<int> pair)
        {
            HashSet<long> inside = new HashSet<long>();
            for (int index = 0; index < pair.Count; index++)
            {
                int[] corners = Faces[pair[index]]!;
                for (int corner = 0; corner < corners.Length; corner++)
                {
                    int next = corners[(corner + 1) % corners.Length];
                    inside.Add(SolidEdge.KeyOf(corners[corner], next));
                }
            }

            Dictionary<int, int> onward = new Dictionary<int, int>();
            int first = -1;
            for (int index = 0; index < pair.Count; index++)
            {
                int[] corners = Faces[pair[index]]!;
                for (int corner = 0; corner < corners.Length; corner++)
                {
                    int from = corners[corner];
                    int to = corners[(corner + 1) % corners.Length];
                    long back = SolidEdge.KeyOf(to, from);
                    if (inside.Contains(back))
                    {
                        continue;
                    }

                    if (!onward.TryAdd(from, to))
                    {
                        return null;
                    }

                    first = from;
                }
            }

            if (first < 0 || onward.Count < 3)
            {
                return null;
            }

            List<int> rim = new List<int>();
            int at = first;
            do
            {
                rim.Add(at);
                if (rim.Count > onward.Count)
                {
                    return null;
                }

                at = onward[at];
            }
            while (at != first);

            if (rim.Count != onward.Count)
            {
                return null;
            }

            return rim.ToArray();
        }

        private static SolidMesh? TryMake(List<Vector3> points, List<IReadOnlyList<int>> faces)
        {
            int cornerCount = 0;
            for (int face = 0; face < faces.Count; face++)
            {
                cornerCount += faces[face].Count;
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

            Vector3[] array = points.ToArray();
            Solid? made;
            string problem;
            if (!Solid.TryCreateOpen(array, corners, sizes, out made, out problem) || made is null)
            {
                return null;
            }

            return new SolidMesh(made);
        }
    }
}
