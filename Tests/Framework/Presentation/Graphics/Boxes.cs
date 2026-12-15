using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Meshes;

namespace Straylight.Framework.Presentation.Graphics.Tests;

/// <summary>Boxes as the tests draw them: six faces of four corners, each facing out, wound clockwise as seen from outside.</summary>
public static class Boxes
{
    // A face's normal, then two axes along it whose cross product is the normal.
    private static readonly Vector3[] Faces = new Vector3[]
    {
        Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
        -Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY,
        Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX,
        -Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ,
        Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY,
        -Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX,
    };

    public const int VertexCount = 24;
    public const int IndexCount = 36;

    /// <summary>A box of the size around the centre, its 24 corners written at the start given.</summary>
    public static void Write(Vector3 center, Vector3 size, Span<Vector3> positions, Span<Vector3> normals, Span<uint> indices, int firstVertex)
    {
        Vector3 half = size / 2;
        for (int face = 0; face < 6; face++)
        {
            Vector3 normal = Faces[face * 3];
            Vector3 u = Faces[(face * 3) + 1];
            Vector3 v = Faces[(face * 3) + 2];
            Vector3 middle = center + (normal * half);
            Vector3 alongU = u * half;
            Vector3 alongV = v * half;
            int corner = face * 4;
            positions[corner] = middle - alongU - alongV;
            positions[corner + 1] = middle + alongU - alongV;
            positions[corner + 2] = middle + alongU + alongV;
            positions[corner + 3] = middle - alongU + alongV;
            for (int i = 0; i < 4; i++)
            {
                normals[corner + i] = normal;
            }

            uint first = (uint)(firstVertex + corner);
            int index = face * 6;
            indices[index] = first;
            indices[index + 1] = first + 2;
            indices[index + 2] = first + 1;
            indices[index + 3] = first;
            indices[index + 4] = first + 3;
            indices[index + 5] = first + 2;
        }
    }

    /// <summary>A box standing on its place, its faces shared out among the parts in order.</summary>
    public static MeshData MakeData(Vector3 size, int parts)
    {
        Vector3[] positions = new Vector3[VertexCount];
        Vector3[] normals = new Vector3[VertexCount];
        uint[] indices = new uint[IndexCount];
        Vector3 center = new Vector3(0, size.Y / 2, 0);
        Write(center, size, positions, normals, indices, 0);
        VertexAttributes[] attributes = new VertexAttributes[VertexCount];
        for (int i = 0; i < VertexCount; i++)
        {
            Vector2 uv = new Vector2(positions[i].X, positions[i].Z);
            attributes[i] = new VertexAttributes(normals[i], uv);
        }

        MeshPart[] meshParts = new MeshPart[parts];
        int firstFace = 0;
        for (int part = 0; part < parts; part++)
        {
            int endFace = (part + 1) * 6 / parts;
            MeshPart made = new MeshPart(firstFace * 6, (endFace - firstFace) * 6, 0, VertexCount);
            made.BaseColor = Vector4.One;
            meshParts[part] = made;
            firstFace = endFace;
        }

        MeshData data = new MeshData();
        data.Positions = positions;
        data.Attributes = attributes;
        data.Indices = indices;
        data.Parts = meshParts;
        return data;
    }
}
