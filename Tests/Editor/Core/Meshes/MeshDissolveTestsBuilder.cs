using System.Collections.Generic;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

/// <summary>
/// The shapes the dissolve tests work on: the 1 m box (corner point 7 on three faces; top face 2, +X side 0) and the box with one
/// loop cut across the edge from point 0 to point 1 at its middle, whose four new points (8 to 11) and four new edges (the loop) lie
/// flat in the faces they split.
/// </summary>
internal static class MeshDissolveTestsBuilder
{
    public static SolidMesh Box()
    {
        return MeshTestsBuilder.Box();
    }

    public static MeshResult Cut()
    {
        SolidMesh box = Box();
        SolidEdge edge = SolidEdge.Of(0, 1);
        MeshResult? cut = MeshLoopCut.Cut(box, edge, 1, 0);
        return cut!;
    }

    public static HashSet<SolidEdge> Edges(IReadOnlyList<SolidEdge> edges)
    {
        HashSet<SolidEdge> set = new HashSet<SolidEdge>();
        for (int index = 0; index < edges.Count; index++)
        {
            set.Add(edges[index]);
        }

        return set;
    }

    /// <summary>Every point and edge of the solid, as Select All leaves them.</summary>
    public static MeshSelection SelectAll(SolidMesh solid)
    {
        MeshSelection selection = new MeshSelection(solid);
        selection.SetElement(MeshElement.Point);
        selection.SelectAll();
        return selection;
    }
}
