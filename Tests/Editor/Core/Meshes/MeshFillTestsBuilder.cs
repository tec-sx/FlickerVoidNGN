using System.Collections.Generic;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

/// <summary>
/// The shapes the fill and join tests work on: the 1 m box (top face 6 7 3 2, +X side 5 1 3 7) with its top deleted, or its top and
/// +X side, and the selections F is pressed on.
/// </summary>
internal static class MeshFillTestsBuilder
{
    public static readonly int[] TopPoints = new int[] { 2, 3, 6, 7 };

    public static SolidMesh Box()
    {
        return MeshTestsBuilder.Box();
    }

    /// <summary>The box with its top deleted as Faces deletes it: a square hole round points 2, 3, 6 and 7.</summary>
    public static SolidMesh OpenTop()
    {
        return Delete(MeshDeleteKind.Faces, MeshDeleteTestsBuilder.Top);
    }

    /// <summary>The box with its top and +X side deleted, keeping every point, so one hole runs round six points.</summary>
    public static SolidMesh OpenCorner()
    {
        return Delete(MeshDeleteKind.OnlyFaces, MeshDeleteTestsBuilder.Top, MeshDeleteTestsBuilder.PlusX);
    }

    public static MeshSelection SelectPoints(SolidMesh solid, params int[] points)
    {
        MeshSelection selection = new MeshSelection(solid);
        selection.SelectPoints(points);
        return selection;
    }

    public static MeshSelection SelectFaces(SolidMesh solid, params int[] faces)
    {
        MeshSelection selection = new MeshSelection(solid);
        selection.SelectFaces(faces);
        return selection;
    }

    /// <summary>The faces whose corners are exactly these points.</summary>
    public static int FindFace(SolidMesh solid, params int[] points)
    {
        HashSet<int> wanted = MeshDeleteTestsBuilder.Set(points);
        for (int face = 0; face < solid.Faces.Count; face++)
        {
            IReadOnlyList<int> corners = solid.Faces[face];
            bool same = corners.Count == wanted.Count;
            for (int corner = 0; corner < corners.Count && same; corner++)
            {
                same = wanted.Contains(corners[corner]);
            }

            if (same)
            {
                return face;
            }
        }

        return -1;
    }

    private static SolidMesh Delete(MeshDeleteKind kind, params int[] faces)
    {
        SolidMesh box = Box();
        MeshSelection selection = SelectFaces(box, faces);
        MeshResult? result = MeshDelete.Delete(box, kind, selection.Points, selection.Edges, selection.Faces);
        return result!.Solid;
    }
}
