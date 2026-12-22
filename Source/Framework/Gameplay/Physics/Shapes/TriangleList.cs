using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Straylight.Framework.Gameplay.Physics.Shapes;

/// <summary>
/// Triangles in world space, three indices each, as the physics world gives the ground and walls under an area: points as x, y, z
/// in one array, so a mesh builder takes them as they are. A triangle's points go round counter-clockwise seen from the side it faces.
/// The triangles of a closed shape (a box, a column, a part of a compound) are named as a solid: what lies within them is not ground.
/// </summary>
public sealed class TriangleList
{
    public float[] Points = new float[3 * 256];
    public int[] Indices = new int[3 * 256];
    public int PointCount;
    public int IndexCount;

    /// <summary>Per solid, its first triangle and its number of triangles, one after the other.</summary>
    public int[] Solids = new int[2 * 32];
    public int SolidCount;

    public int TriangleCount
    {
        get
        {
            return IndexCount / 3;
        }
    }

    public void Clear()
    {
        PointCount = 0;
        IndexCount = 0;
        SolidCount = 0;
    }

    public int AddPoint(Vector3 point)
    {
        int at = PointCount * 3;
        if (at + 3 > Points.Length)
        {
            GrowPoints();
        }

        Points[at] = point.X;
        Points[at + 1] = point.Y;
        Points[at + 2] = point.Z;
        PointCount++;
        return PointCount - 1;
    }

    public void AddTriangle(int a, int b, int c)
    {
        if (IndexCount + 3 > Indices.Length)
        {
            GrowIndices();
        }

        Indices[IndexCount] = a;
        Indices[IndexCount + 1] = b;
        Indices[IndexCount + 2] = c;
        IndexCount += 3;
    }

    /// <summary>Names the triangles from the first given, as many as given, as the faces of one closed shape.</summary>
    public void AddSolid(int firstTriangle, int triangleCount)
    {
        if (SolidCount * 2 + 2 > Solids.Length)
        {
            GrowSolids();
        }

        Solids[SolidCount * 2] = firstTriangle;
        Solids[SolidCount * 2 + 1] = triangleCount;
        SolidCount++;
    }

    public Vector3 GetPoint(int index)
    {
        int at = index * 3;
        return new Vector3(Points[at], Points[at + 1], Points[at + 2]);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowPoints()
    {
        Array.Resize(ref Points, Points.Length * 2);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowSolids()
    {
        Array.Resize(ref Solids, Solids.Length * 2);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowIndices()
    {
        Array.Resize(ref Indices, Indices.Length * 2);
    }
}
