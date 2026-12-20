using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// Blender's join of faces (BM_faces_join) on a solid: faces that meet edge to edge become one face round their rim, in their
/// winding, and the edges and points inside go. Faces whose rim is not one loop (a hole among them, or a point where the rim
/// touches itself) are not joined, as Blender leaves them.
/// </summary>
public static class MeshJoin
{
    /// <summary>The rim of the faces, its points in their winding; null when it is not one loop of three points or more.</summary>
    public static int[]? GetRim(SolidMesh solid, IReadOnlyCollection<int> faces)
    {
        HashSet<long> inside = new HashSet<long>();
        foreach (int face in faces)
        {
            IReadOnlyList<int> corners = solid.Faces[face];
            for (int corner = 0; corner < corners.Count; corner++)
            {
                int next = corners[(corner + 1) % corners.Count];
                inside.Add(SolidEdge.KeyOf(corners[corner], next));
            }
        }

        Dictionary<int, int> onward = new Dictionary<int, int>();
        int first = -1;
        foreach (int face in faces)
        {
            IReadOnlyList<int> corners = solid.Faces[face];
            for (int corner = 0; corner < corners.Count; corner++)
            {
                int from = corners[corner];
                int to = corners[(corner + 1) % corners.Count];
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

    /// <summary>
    /// The groups of the faces that meet across an edge with a face of the group on both sides (Blender's manifold island walk), in
    /// order of their lowest face; a face on its own is a group of one.
    /// </summary>
    public static List<List<int>> GetRegions(SolidMesh solid, IReadOnlySet<int> faces)
    {
        MeshTopology topology = new MeshTopology(solid);
        Dictionary<int, int> group = new Dictionary<int, int>();
        List<List<int>> regions = new List<List<int>>();
        for (int face = 0; face < solid.Faces.Count; face++)
        {
            if (!faces.Contains(face) || group.ContainsKey(face))
            {
                continue;
            }

            List<int> region = new List<int>();
            Stack<int> open = new Stack<int>();
            open.Push(face);
            group.Add(face, regions.Count);
            while (open.Count > 0)
            {
                int at = open.Pop();
                region.Add(at);
                List<SolidEdge> sides = topology.GetFaceEdges(at);
                for (int index = 0; index < sides.Count; index++)
                {
                    int along = topology.GetAlong(sides[index]);
                    int back = topology.GetBack(sides[index]);
                    int other = along;
                    if (along == at)
                    {
                        other = back;
                    }

                    if (other >= 0 && faces.Contains(other) && !group.ContainsKey(other))
                    {
                        group.Add(other, regions.Count);
                        open.Push(other);
                    }
                }
            }

            region.Sort();
            regions.Add(region);
        }

        return regions;
    }

    /// <summary>
    /// The solid with each region of two faces or more joined into one face, those regions' points left on no face taken away, and
    /// the joined faces in <paramref name="joined"/>; null when no region joins.
    /// </summary>
    public static SolidMesh? Join(SolidMesh solid, List<List<int>> regions, List<int> joined)
    {
        joined.Clear();
        bool[] goes = new bool[solid.Faces.Count];
        List<int[]> rims = new List<int[]>();
        for (int index = 0; index < regions.Count; index++)
        {
            List<int> region = regions[index];
            if (region.Count < 2)
            {
                continue;
            }

            int[]? rim = GetRim(solid, region);
            if (rim is null)
            {
                continue;
            }

            rims.Add(rim);
            for (int face = 0; face < region.Count; face++)
            {
                goes[region[face]] = true;
            }
        }

        if (rims.Count == 0)
        {
            return null;
        }

        List<IReadOnlyList<int>> faces = new List<IReadOnlyList<int>>();
        bool[] used = new bool[solid.Points.Count];
        bool[] wasOnJoined = new bool[solid.Points.Count];
        for (int face = 0; face < solid.Faces.Count; face++)
        {
            IReadOnlyList<int> corners = solid.Faces[face];
            for (int corner = 0; corner < corners.Count; corner++)
            {
                if (goes[face])
                {
                    wasOnJoined[corners[corner]] = true;
                }
                else
                {
                    used[corners[corner]] = true;
                }
            }

            if (!goes[face])
            {
                faces.Add(corners);
            }
        }

        for (int index = 0; index < rims.Count; index++)
        {
            int[] rim = rims[index];
            for (int corner = 0; corner < rim.Length; corner++)
            {
                used[rim[corner]] = true;
            }

            faces.Add(rim);
        }

        int start = faces.Count - rims.Count;
        SolidMesh? result = Renumber(solid, faces, used, wasOnJoined);
        for (int face = start; face < faces.Count; face++)
        {
            joined.Add(face);
        }

        return result;
    }

    // The faces with the points of the joined faces that are on no face now taken away, the others kept in order.
    private static SolidMesh Renumber(SolidMesh solid, List<IReadOnlyList<int>> faces, bool[] used, bool[] wasOnJoined)
    {
        int[] number = new int[solid.Points.Count];
        List<Vector3> kept = new List<Vector3>();
        for (int point = 0; point < number.Length; point++)
        {
            number[point] = -1;
            if (used[point] || !wasOnJoined[point])
            {
                number[point] = kept.Count;
                kept.Add(solid.Points[point]);
            }
        }

        List<IReadOnlyList<int>> renumbered = new List<IReadOnlyList<int>>();
        for (int face = 0; face < faces.Count; face++)
        {
            IReadOnlyList<int> corners = faces[face];
            int[] list = new int[corners.Count];
            for (int corner = 0; corner < corners.Count; corner++)
            {
                list[corner] = number[corners[corner]];
            }

            renumbered.Add(list);
        }

        return new SolidMesh(kept, renumbered);
    }
}
