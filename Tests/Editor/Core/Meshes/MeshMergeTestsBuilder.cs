using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

/// <summary>
/// The 1 m box the merge tests work on (point <c>i</c> at x = ±0.5 by bit 0, y = 0 or 1 by bit 1, z = ±0.5 by bit 2), and the box
/// with a loop cut a tenth of a millimetre from its first ring, so its new points lie just beside old ones.
/// </summary>
internal static class MeshMergeTestsBuilder
{
    /// <summary>How far the near cut's new points lie from the old ones, in metres.</summary>
    public const float NearGap = 0.0001f;

    public static SolidMesh Box()
    {
        return MeshTestsBuilder.Box();
    }

    /// <summary>
    /// The box cut across the edge from point 0 to point 1 near point 1's end, its new points (after the eight old ones) then put a
    /// tenth of a millimetre from the old side, as the cut itself keeps a centimetre away.
    /// </summary>
    public static SolidMesh NearCut()
    {
        SolidMesh box = Box();
        SolidEdge edge = SolidEdge.Of(0, 1);
        MeshResult? cut = MeshLoopCut.Cut(box, edge, 1, 1);
        SolidMesh solid = cut!.Solid;
        Vector3[] points = new Vector3[solid.Points.Count];
        for (int point = 0; point < points.Length; point++)
        {
            Vector3 place = solid.Points[point];
            if (point >= 8)
            {
                float side = MathF.Sign(place.X);
                place.X = side * (0.5f - NearGap);
            }

            points[point] = place;
        }

        return new SolidMesh(points, solid.Faces);
    }

    public static HashSet<int> Set(params int[] points)
    {
        HashSet<int> set = new HashSet<int>();
        for (int index = 0; index < points.Length; index++)
        {
            set.Add(points[index]);
        }

        return set;
    }

    public static HashSet<int> All(SolidMesh solid)
    {
        HashSet<int> set = new HashSet<int>();
        for (int point = 0; point < solid.Points.Count; point++)
        {
            set.Add(point);
        }

        return set;
    }

    /// <summary>The points from the given number on: a cut's new points.</summary>
    public static HashSet<int> From(SolidMesh solid, int first)
    {
        HashSet<int> set = new HashSet<int>();
        for (int point = first; point < solid.Points.Count; point++)
        {
            set.Add(point);
        }

        return set;
    }

    /// <summary>Whether the solid has a point at the place, to a hundredth of a millimetre.</summary>
    public static bool HasPointAt(SolidMesh solid, Vector3 place)
    {
        for (int point = 0; point < solid.Points.Count; point++)
        {
            if (Vector3.Distance(solid.Points[point], place) < 0.00001f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The selected point's place.</summary>
    public static Vector3 GetSelected(MeshResult result)
    {
        foreach (int point in result.Points)
        {
            return result.Solid.Points[point];
        }

        throw new InvalidOperationException("Nothing is selected.");
    }
}
