using System.Collections.Generic;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

/// <summary>
/// The 1 m box the delete tests work on (point <c>i</c> at x = ±0.5 by bit 0, y = 0 or 1 by bit 1, z = ±0.5 by bit 2; face 2 is the
/// top, 6 7 3 2, face 0 the +X side) and the selections they delete.
/// </summary>
internal static class MeshDeleteTestsBuilder
{
    public const int Top = 2;
    public const int PlusX = 0;

    public static SolidMesh Box()
    {
        return MeshTestsBuilder.Box();
    }

    public static HashSet<int> Set(params int[] numbers)
    {
        HashSet<int> set = new HashSet<int>();
        for (int index = 0; index < numbers.Length; index++)
        {
            set.Add(numbers[index]);
        }

        return set;
    }

    public static HashSet<SolidEdge> Edges(params SolidEdge[] edges)
    {
        HashSet<SolidEdge> set = new HashSet<SolidEdge>();
        for (int index = 0; index < edges.Length; index++)
        {
            set.Add(edges[index]);
        }

        return set;
    }

    /// <summary>The selection of the faces as face mode flushes it: their points and edges too.</summary>
    public static MeshSelection SelectFaces(SolidMesh solid, params int[] faces)
    {
        MeshSelection selection = new MeshSelection(solid);
        selection.SelectFaces(faces);
        return selection;
    }
}
