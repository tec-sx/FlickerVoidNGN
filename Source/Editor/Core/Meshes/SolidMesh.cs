using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// The mesh tools' working copy of a solid, as lists they read and build anew: its points and each face's points' numbers. Made over
/// a Framework <see cref="Solid"/>, so a shape that has a face turned the wrong way or names a point it lacks is refused; one with
/// holes is kept while it is edited (<see cref="IsClosed"/>), as Blender keeps them, and Done asks to fill them.
/// </summary>
public sealed class SolidMesh
{
    private readonly Solid _solid;
    private readonly Vector3[] _points;
    private readonly int[][] _faces;

    public SolidMesh(IReadOnlyList<Vector3> points, IReadOnlyList<IReadOnlyList<int>> faces)
    {
        int cornerCount = 0;
        for (int face = 0; face < faces.Count; face++)
        {
            cornerCount += faces[face].Count;
        }

        Vector3[] pointArray = new Vector3[points.Count];
        for (int point = 0; point < points.Count; point++)
        {
            pointArray[point] = points[point];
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

        _solid = Solid.CreateOpen(pointArray, corners, sizes);
        _points = pointArray;
        _faces = SplitFaces(_solid);
    }

    public SolidMesh(Solid solid)
    {
        _solid = solid;
        _points = solid.Points.ToArray();
        _faces = SplitFaces(solid);
    }

    /// <summary>The Framework solid this copy is of.</summary>
    public Solid Solid
    {
        get { return _solid; }
    }

    public IReadOnlyList<Vector3> Points
    {
        get { return _points; }
    }

    /// <summary>Whether every edge has a face on each side, with no hole.</summary>
    public bool IsClosed
    {
        get { return _solid.IsClosed; }
    }

    public IReadOnlyList<IReadOnlyList<int>> Faces
    {
        get { return _faces; }
    }

    public static SolidMesh Box(Vector3 size)
    {
        Solid box = Solid.Box(size);
        return new SolidMesh(box);
    }

    public static SolidMesh Cylinder(float radius, float height, int sides)
    {
        Solid cylinder = Solid.Cylinder(radius, height, sides);
        return new SolidMesh(cylinder);
    }

    public SolidMesh Transform(Matrix4x4 matrix)
    {
        Solid moved = _solid.Transform(in matrix);
        return new SolidMesh(moved);
    }

    private static int[][] SplitFaces(Solid solid)
    {
        int[][] faces = new int[solid.FaceCount][];
        for (int face = 0; face < faces.Length; face++)
        {
            ReadOnlySpan<int> corners = solid.GetFace(face);
            faces[face] = corners.ToArray();
        }

        return faces;
    }
}
