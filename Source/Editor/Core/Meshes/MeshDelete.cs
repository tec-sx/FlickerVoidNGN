using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// Blender's Delete (X) on a solid, as its delete context takes it: Points takes the selected points and every face on them; Edges
/// the faces on the selected edges and those edges' ends that are left on no face; Faces the selected faces and the points left on
/// no face; Only Edges &amp; Faces and Only Faces take the same faces and leave every point. A point Blender keeps on an edge alone
/// stays here on no face, as a solid holds no edge without a face. What is left may have holes; null when nothing is selected for
/// the kind or no face would be left.
/// </summary>
public static class MeshDelete
{
    public static MeshResult? Delete(SolidMesh solid, MeshDeleteKind kind, IReadOnlySet<int> points, IReadOnlySet<SolidEdge> edges, IReadOnlySet<int> faces)
    {
        bool[] goes = new bool[solid.Faces.Count];
        bool any = false;
        for (int face = 0; face < goes.Length; face++)
        {
            goes[face] = IsTaken(solid, face, kind, points, edges, faces);
            any = any || goes[face];
        }

        bool pointsGo = kind == MeshDeleteKind.Points && points.Count > 0;
        if (!any && !pointsGo)
        {
            return null;
        }

        bool[] used = new bool[solid.Points.Count];
        for (int face = 0; face < goes.Length; face++)
        {
            if (!goes[face])
            {
                IReadOnlyList<int> corners = solid.Faces[face];
                for (int corner = 0; corner < corners.Count; corner++)
                {
                    used[corners[corner]] = true;
                }
            }
        }

        bool[] dropped = new bool[solid.Points.Count];
        if (kind == MeshDeleteKind.Points)
        {
            foreach (int point in points)
            {
                dropped[point] = true;
            }
        }
        else if (kind == MeshDeleteKind.Edges)
        {
            foreach (SolidEdge edge in edges)
            {
                dropped[edge.A] = !used[edge.A];
                dropped[edge.B] = !used[edge.B];
            }
        }
        else if (kind == MeshDeleteKind.Faces)
        {
            foreach (int face in faces)
            {
                IReadOnlyList<int> corners = solid.Faces[face];
                for (int corner = 0; corner < corners.Count; corner++)
                {
                    int point = corners[corner];
                    dropped[point] = !used[point];
                }
            }
        }

        return Rebuild(solid, goes, dropped);
    }

    private static bool IsTaken(SolidMesh solid, int face, MeshDeleteKind kind, IReadOnlySet<int> points, IReadOnlySet<SolidEdge> edges, IReadOnlySet<int> faces)
    {
        IReadOnlyList<int> corners = solid.Faces[face];
        if (kind == MeshDeleteKind.Faces || kind == MeshDeleteKind.OnlyFaces)
        {
            return faces.Contains(face);
        }

        for (int corner = 0; corner < corners.Count; corner++)
        {
            int point = corners[corner];
            if (kind == MeshDeleteKind.Points)
            {
                if (points.Contains(point))
                {
                    return true;
                }

                continue;
            }

            int nextCorner = corner + 1;
            if (nextCorner == corners.Count)
            {
                nextCorner = 0;
            }

            SolidEdge side = SolidEdge.Of(point, corners[nextCorner]);
            if (edges.Contains(side))
            {
                return true;
            }
        }

        return false;
    }

    // The faces that stay, with the points that stay renumbered in order; null when no face is left.
    private static MeshResult? Rebuild(SolidMesh solid, bool[] goes, bool[] dropped)
    {
        int[] number = new int[solid.Points.Count];
        List<Vector3> kept = new List<Vector3>();
        for (int point = 0; point < number.Length; point++)
        {
            number[point] = -1;
            if (!dropped[point])
            {
                number[point] = kept.Count;
                kept.Add(solid.Points[point]);
            }
        }

        List<IReadOnlyList<int>> faces = new List<IReadOnlyList<int>>();
        for (int face = 0; face < goes.Length; face++)
        {
            if (goes[face])
            {
                continue;
            }

            IReadOnlyList<int> corners = solid.Faces[face];
            int[] renumbered = new int[corners.Count];
            for (int corner = 0; corner < corners.Count; corner++)
            {
                renumbered[corner] = number[corners[corner]];
            }

            faces.Add(renumbered);
        }

        if (faces.Count == 0)
        {
            return null;
        }

        SolidMesh result = new SolidMesh(kept, faces);
        return new MeshResult(result, new List<int>());
    }
}
