using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;

using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;

namespace Straylight.Editor.Assets;

/// <summary>A depth-tested orthographic sketch of the glTF default scene in its resting pose.</summary>
internal static class ModelThumbnail
{
    private const int Width = ThumbnailSource.Width;
    private const int Height = ThumbnailSource.Height;

    internal static uint[] Draw(Stream stream, FileReaderCallback read, CancellationToken stop)
    {
        ReadContext context = ReadContext.Create(read);
        context.Validation = ValidationMode.TryFix;
        ModelRoot model = context.ReadSchema2(stream);
        if (model.DefaultScene == null)
        {
            throw new InvalidDataException();
        }

        Matrix4x4 view = Matrix4x4.CreateFromYawPitchRoll(-0.53f, 0.32f, 0);
        Vector3 minimum = new Vector3(float.PositiveInfinity);
        Vector3 maximum = new Vector3(float.NegativeInfinity);
        List<Part> parts = new List<Part>();
        int budget = 1_000_000;
        foreach (Node node in Node.Flatten(model.DefaultScene))
        {
            stop.ThrowIfCancellationRequested();
            if (node.Mesh == null)
            {
                continue;
            }

            Matrix4x4 transform = node.WorldMatrix * view;
            foreach (MeshPrimitive primitive in node.Mesh.Primitives)
            {
                Accessor accessor = primitive.GetVertexAccessor("POSITION");
                if (accessor == null)
                {
                    continue;
                }

                IAccessorArray<Vector3> positions = accessor.AsVector3Array();
                budget -= positions.Count;
                if (budget < 0)
                {
                    throw new InvalidDataException("Model too large for a thumbnail.");
                }

                Vector3[] points = new Vector3[positions.Count];
                for (int index = 0; index < points.Length; index++)
                {
                    if ((index & 4095) == 0)
                    {
                        stop.ThrowIfCancellationRequested();
                    }

                    Vector3 point = Vector3.Transform(positions[index], transform);
                    points[index] = point;
                    minimum = Vector3.Min(minimum, point);
                    maximum = Vector3.Max(maximum, point);
                }

                Part part = new Part(primitive, points);
                parts.Add(part);
            }
        }

        Vector3 extent = maximum - minimum;
        float scale = Math.Min((Width - 12) / extent.X, (Height - 12) / extent.Y);
        if (!float.IsFinite(scale) || scale <= 0)
        {
            throw new InvalidDataException();
        }

        Vector3 center = (minimum + maximum) * 0.5f;
        Vector3 screen = new Vector3(Width / 2, Height / 2, 0);
        Vector3 sizes = new Vector3(scale, -scale, scale);
        uint[] pixels = new uint[Width * Height];
        float[] depth = new float[pixels.Length];
        Array.Fill(depth, float.NegativeInfinity);
        foreach (Part part in parts)
        {
            Vector3[] points = part.Points;
            for (int index = 0; index < points.Length; index++)
            {
                points[index] = (points[index] - center) * sizes + screen;
            }

            MaterialChannel? channel = part.Primitive.Material?.FindChannel("BaseColor");
            Vector4 color = channel?.Color ?? Vector4.One;
            Vector3 tint = new Vector3(color.X, color.Y, color.Z);
            foreach (ValueTuple<int, int, int> face in part.Primitive.GetTriangleIndices())
            {
                stop.ThrowIfCancellationRequested();
                Triangle(points[face.Item1], points[face.Item2], points[face.Item3], tint, pixels, depth);
            }
        }

        if (Array.TrueForAll(pixels, IsEmpty))
        {
            throw new InvalidDataException();
        }

        return pixels;
    }

    private static bool IsEmpty(uint pixel)
    {
        return pixel == 0;
    }

    internal static void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 tint, uint[] pixels, float[] depth)
    {
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 normal = Vector3.Cross(ab, ac);
        if (Math.Abs(normal.Z) < 0.0001f)
        {
            return;
        }

        float reciprocal = 1 / normal.Z;
        Vector3 direction = Vector3.Normalize(normal);
        Vector3 lamp = new Vector3(-0.48f, -0.64f, 0.6f);
        float light = Vector3.Dot(direction, lamp) * Math.Sign(normal.Z);
        Vector3 shade = tint * (0.18f + Math.Max(light, 0) * 0.82f);
        uint color = ThumbnailSource.Color(shade);
        Vector3 minimum = Vector3.Min(a, b);
        minimum = Vector3.Min(minimum, c);
        Vector3 maximum = Vector3.Max(a, b);
        maximum = Vector3.Max(maximum, c);
        int left = Math.Max(0, (int)minimum.X);
        int top = Math.Max(0, (int)minimum.Y);
        int right = Math.Min(Width - 1, (int)maximum.X);
        int bottom = Math.Min(Height - 1, (int)maximum.Y);
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                float dx = x + 0.5f - a.X;
                float dy = y + 0.5f - a.Y;
                float u = (dx * ac.Y - dy * ac.X) * reciprocal;
                float v = (dy * ab.X - dx * ab.Y) * reciprocal;
                if (u < 0 || v < 0 || u + v > 1)
                {
                    continue;
                }

                float z = a.Z + u * ab.Z + v * ac.Z;
                int offset = y * Width + x;
                if (z > depth[offset])
                {
                    depth[offset] = z;
                    pixels[offset] = color;
                }
            }
        }
    }

    private readonly struct Part
    {
        internal readonly MeshPrimitive Primitive;
        internal readonly Vector3[] Points;

        internal Part(MeshPrimitive primitive, Vector3[] points)
        {
            Primitive = primitive;
            Points = points;
        }
    }
}
