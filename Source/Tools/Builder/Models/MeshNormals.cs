using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>
/// Makes a mesh's normals anew from its triangles, flat or smooth, as a model's import settings ask: the vertices made, their
/// triangles, and the vertex each was made from, which their skins are read from. Front faces wind clockwise.
/// </summary>
internal static class MeshNormals
{
    /// <summary>Each triangle's corners as vertices of their own, in the order the indices name them, facing as the triangle does.</summary>
    public static (MeshVertex[] Vertices, uint[] Indices, int[] Sources) Flatten(MeshVertex[] vertices, uint[] indices)
    {
        Vector3[] faces = FaceNormals(vertices, indices);
        MeshVertex[] flat = new MeshVertex[indices.Length];
        uint[] order = new uint[indices.Length];
        int[] sources = new int[indices.Length];
        for (int corner = 0; corner < indices.Length; corner++)
        {
            int source = (int)indices[corner];
            Vector3 normal = faces[corner / 3];
            if (normal == Vector3.Zero)
            {
                normal = Vector3.UnitZ;
            }

            flat[corner] = vertices[source] with { Normal = normal };
            order[corner] = (uint)corner;
            sources[corner] = source;
        }

        return (flat, order, sources);
    }

    /// <summary>
    /// Each corner facing the average of the faces that meet at its position, weighted by their angles there, counting only the
    /// faces turned less than <paramref name="smoothingAngle"/> degrees from its own, so sharper edges stay hard. Corners of a
    /// vertex that came out alike share one vertex again.
    /// </summary>
    public static (MeshVertex[] Vertices, uint[] Indices, int[] Sources) Smooth(MeshVertex[] vertices, uint[] indices, float smoothingAngle)
    {
        Vector3[] faces = FaceNormals(vertices, indices);
        float[] angles = CornerAngles(vertices, indices);
        Dictionary<Vector3, List<int>> cornersAt = [];
        for (int corner = 0; corner < indices.Length; corner++)
        {
            Vector3 position = vertices[indices[corner]].Position;
            if (!cornersAt.TryGetValue(position, out List<int>? corners))
            {
                corners = [];
                cornersAt.Add(position, corners);
            }

            corners.Add(corner);
        }

        float radians = smoothingAngle * (MathF.PI / 180);
        float least = MathF.Cos(radians);
        List<MeshVertex> smooth = [];
        List<int> sources = [];
        uint[] order = new uint[indices.Length];
        Dictionary<(uint Source, Vector3 Normal), uint> made = [];
        for (int corner = 0; corner < indices.Length; corner++)
        {
            uint source = indices[corner];
            Vector3 face = faces[corner / 3];
            Vector3 sum = Vector3.Zero;
            foreach (int other in cornersAt[vertices[source].Position])
            {
                Vector3 otherFace = faces[other / 3];
                if (Vector3.Dot(otherFace, face) >= least)
                {
                    sum += otherFace * angles[other];
                }
            }

            Vector3 normal = face;
            float length = sum.Length();
            if (length > 0)
            {
                normal = sum / length;
            }

            if (normal == Vector3.Zero)
            {
                normal = Vector3.UnitZ;
            }

            if (!made.TryGetValue((source, normal), out uint vertex))
            {
                vertex = (uint)smooth.Count;
                made.Add((source, normal), vertex);
                smooth.Add(vertices[source] with { Normal = normal });
                sources.Add((int)source);
            }

            order[corner] = vertex;
        }

        return ([.. smooth], order, [.. sources]);
    }

    // Each triangle's facing, zero for a triangle without area.
    private static Vector3[] FaceNormals(MeshVertex[] vertices, uint[] indices)
    {
        Vector3[] faces = new Vector3[indices.Length / 3];
        for (int triangle = 0; triangle < faces.Length; triangle++)
        {
            Vector3 first = vertices[indices[triangle * 3]].Position;
            Vector3 second = vertices[indices[(triangle * 3) + 1]].Position;
            Vector3 third = vertices[indices[(triangle * 3) + 2]].Position;
            Vector3 cross = Vector3.Cross(third - first, second - first);
            float length = cross.Length();
            if (length > 0)
            {
                faces[triangle] = cross / length;
            }
        }

        return faces;
    }

    // The angle each triangle has at each of its corners, in radians.
    private static float[] CornerAngles(MeshVertex[] vertices, uint[] indices)
    {
        float[] angles = new float[indices.Length];
        for (int corner = 0; corner < indices.Length; corner++)
        {
            int start = corner - (corner % 3);
            Vector3 at = vertices[indices[corner]].Position;
            Vector3 next = vertices[indices[start + ((corner + 1) % 3)]].Position;
            Vector3 previous = vertices[indices[start + ((corner + 2) % 3)]].Position;
            Vector3 toNext = next - at;
            Vector3 toPrevious = previous - at;
            float lengths = toNext.Length() * toPrevious.Length();
            if (lengths > 0)
            {
                float cosine = Vector3.Dot(toNext, toPrevious) / lengths;
                float clamped = Math.Clamp(cosine, -1, 1);
                angles[corner] = MathF.Acos(clamped);
            }
        }

        return angles;
    }
}
