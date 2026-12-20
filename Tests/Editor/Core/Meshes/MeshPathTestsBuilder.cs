using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Meshes;

namespace Straylight.Editor.Core.Tests.Meshes;

/// <summary>The shapes the path and linked tests walk: a bar of square rings (point <c>ring * 4 + side</c>) and two boxes apart in one solid.</summary>
internal static class MeshPathTestsBuilder
{
    public static readonly HashSet<int> NoPoints = new HashSet<int>();

    public static SolidMesh Bar()
    {
        return MeshTestsBuilder.Bar(4);
    }

    public static MeshTopology Topology(SolidMesh solid)
    {
        return new MeshTopology(solid);
    }

    /// <summary>Two 1 m boxes 3 m apart: points 0 to 7 are the first, 8 to 15 the second.</summary>
    public static SolidMesh TwoBoxes()
    {
        SolidMesh box = MeshTestsBuilder.Box();
        List<Vector3> points = new List<Vector3>();
        List<IReadOnlyList<int>> faces = new List<IReadOnlyList<int>>();
        int count = box.Points.Count;
        for (int copy = 0; copy < 2; copy++)
        {
            Vector3 offset = new Vector3(3 * copy, 0, 0);
            for (int point = 0; point < count; point++)
            {
                points.Add(box.Points[point] + offset);
            }

            for (int face = 0; face < box.Faces.Count; face++)
            {
                IReadOnlyList<int> corners = box.Faces[face];
                int[] moved = new int[corners.Count];
                for (int corner = 0; corner < corners.Count; corner++)
                {
                    moved[corner] = corners[corner] + (copy * count);
                }

                faces.Add(moved);
            }
        }

        return new SolidMesh(points, faces);
    }

    public static HashSet<int> Range(int from, int count)
    {
        HashSet<int> set = new HashSet<int>();
        for (int index = 0; index < count; index++)
        {
            set.Add(from + index);
        }

        return set;
    }
}
