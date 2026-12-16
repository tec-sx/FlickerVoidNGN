using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Meshes;

namespace Straylight.Editor.Materials;

/// <summary>
/// The light grey sphere, cube and plane the material editor previews materials on, as model files, wound like imported models:
/// clockwise seen from outside. Grey rather than white leaves room for light and rim before the image clips.
/// </summary>
public static class PreviewMeshes
{
    private static readonly Vector4 Grey = new Vector4(0.6f, 0.6f, 0.6f, 1);

    public static byte[] CreateSphere(float radius, int rings, int segments)
    {
        int stride = segments + 1;
        Vector3[] positions = new Vector3[(rings + 1) * stride];
        Vector3[] normals = new Vector3[positions.Length];
        Vector2[] coordinates = new Vector2[positions.Length];
        for (int ring = 0; ring <= rings; ring++)
        {
            float v = ring / (float)rings;
            float polar = v * MathF.PI;
            for (int segment = 0; segment <= segments; segment++)
            {
                float u = segment / (float)segments;
                float azimuth = u * MathF.Tau;
                Vector3 normal = new Vector3(MathF.Sin(polar) * MathF.Cos(azimuth), MathF.Cos(polar), MathF.Sin(polar) * MathF.Sin(azimuth));
                int at = (ring * stride) + segment;
                positions[at] = normal * radius;
                normals[at] = normal;
                coordinates[at] = new Vector2(u, v);
            }
        }

        uint[] indices = new uint[rings * segments * 6];
        int index = 0;
        for (int ring = 0; ring < rings; ring++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                uint topLeft = (uint)((ring * stride) + segment);
                uint topRight = topLeft + 1;
                uint bottomLeft = topLeft + (uint)stride;
                uint bottomRight = bottomLeft + 1;
                indices[index] = topLeft;
                indices[index + 1] = bottomLeft;
                indices[index + 2] = topRight;
                indices[index + 3] = topRight;
                indices[index + 4] = bottomLeft;
                indices[index + 5] = bottomRight;
                index += 6;
            }
        }

        return Write(positions, normals, coordinates, indices);
    }

    public static byte[] CreateCube(float size)
    {
        Vector3[] faces = new Vector3[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
        Vector3[] positions = new Vector3[24];
        Vector3[] normals = new Vector3[24];
        Vector2[] coordinates = new Vector2[24];
        uint[] indices = new uint[36];
        float half = size / 2;
        for (int face = 0; face < faces.Length; face++)
        {
            Vector3 normal = faces[face];
            Vector3 side = GetSide(normal);
            Vector3 up = Vector3.Cross(normal, side);
            Vector3 centre = normal * half;
            int first = face * 4;
            positions[first] = centre - (side * half) - (up * half);
            positions[first + 1] = centre + (side * half) - (up * half);
            positions[first + 2] = centre + (side * half) + (up * half);
            positions[first + 3] = centre - (side * half) + (up * half);
            coordinates[first] = new Vector2(0, 1);
            coordinates[first + 1] = new Vector2(1, 1);
            coordinates[first + 2] = new Vector2(1, 0);
            coordinates[first + 3] = new Vector2(0, 0);
            for (int corner = 0; corner < 4; corner++)
            {
                normals[first + corner] = normal;
            }

            int at = face * 6;
            indices[at] = (uint)first;
            indices[at + 1] = (uint)(first + 2);
            indices[at + 2] = (uint)(first + 1);
            indices[at + 3] = (uint)first;
            indices[at + 4] = (uint)(first + 3);
            indices[at + 5] = (uint)(first + 2);
        }

        return Write(positions, normals, coordinates, indices);
    }

    /// <summary>A square facing +Z, its uvs running once across it.</summary>
    public static byte[] CreatePlane(float size)
    {
        float half = size / 2;
        Vector3[] positions = new Vector3[]
        {
            new Vector3(-half, -half, 0),
            new Vector3(half, -half, 0),
            new Vector3(half, half, 0),
            new Vector3(-half, half, 0),
        };
        Vector3[] normals = new Vector3[] { Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ };
        Vector2[] coordinates = new Vector2[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
        uint[] indices = new uint[] { 0, 2, 1, 0, 3, 2 };
        return Write(positions, normals, coordinates, indices);
    }

    /// <summary>A direction along the face, picked so side, up and normal turn the same way on every face.</summary>
    private static Vector3 GetSide(Vector3 normal)
    {
        if (MathF.Abs(normal.Y) > 0.5f)
        {
            return Vector3.UnitX;
        }

        return Vector3.Cross(Vector3.UnitY, normal);
    }

    private static byte[] Write(Vector3[] positions, Vector3[] normals, Vector2[] coordinates, uint[] indices)
    {
        ModelFileWriter model = new ModelFileWriter();
        ModelFileWriter.Part part = model.Add(positions, indices);
        part.Normals = normals;
        part.Coordinates = coordinates;
        part.Color = Grey;
        return model.Write();
    }
}
