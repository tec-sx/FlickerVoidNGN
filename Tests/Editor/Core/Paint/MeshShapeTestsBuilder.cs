using System;
using System.Numerics;

using Straylight.Editor.Core.Paint;
using Straylight.Engine.Graphics.Meshes;

namespace Straylight.Editor.Core.Tests.Paint;

/// <summary>Shapes of triangles that share no corners, wound clockwise seen from their fronts, each corner's normal its triangle's.</summary>
internal static class MeshShapeTestsBuilder
{
    /// <summary>Two metres wide and high about the origin, facing +z.</summary>
    public static MeshShape BuildWall()
    {
        return Build(new Vector3[]
        {
            new Vector3(-1, -1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0),
            new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0),
        });
    }

    /// <summary>So many cells of a metre each way from the origin, up and down in waves, seen from above.</summary>
    public static MeshShape BuildHills(int cells)
    {
        Vector3[] corners = new Vector3[cells * cells * 6];
        int at = 0;
        for (int z = 0; z < cells; z++)
        {
            for (int x = 0; x < cells; x++)
            {
                corners[at] = GetHill(x, z);
                corners[at + 1] = GetHill(x + 1, z);
                corners[at + 2] = GetHill(x, z + 1);
                corners[at + 3] = GetHill(x + 1, z);
                corners[at + 4] = GetHill(x + 1, z + 1);
                corners[at + 5] = GetHill(x, z + 1);
                at += 6;
            }
        }

        return Build(corners);
    }

    public static MeshShape Build(Vector3[] corners)
    {
        VertexAttributes[] attributes = new VertexAttributes[corners.Length];
        uint[] indices = new uint[corners.Length];
        for (int corner = 0; corner < corners.Length; corner++)
        {
            int first = corner - (corner % 3);
            Vector3 normal = Vector3.Cross(corners[first + 2] - corners[first], corners[first + 1] - corners[first]);
            attributes[corner].Normal = Vector3.Normalize(normal);
            indices[corner] = (uint)corner;
        }

        MeshCopy mesh = new MeshCopy(corners, attributes, indices, new int[] { 0 }, new int[] { 0, corners.Length }, 1);
        return new MeshShape(mesh);
    }

    private static Vector3 GetHill(int x, int z)
    {
        float height = MathF.Sin(x * 0.7f) * MathF.Cos(z * 0.5f) * 2;
        return new Vector3(x, height, z);
    }
}
