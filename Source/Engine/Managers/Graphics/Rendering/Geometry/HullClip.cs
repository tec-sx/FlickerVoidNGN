using System;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// The corners of where a hexahedron, such as a view cut at the shadow distance, overlaps a box: each shape's corners inside the
/// other and where each shape's edges cross the other's faces.
/// </summary>
internal static class HullClip
{
    /// <summary>The most points <see cref="Clip"/> gives: both shapes' corners, and every edge of each through every face of the other.</summary>
    public const int MaxPoints = 8 + 8 + (2 * 12 * 6);

    private const float Tolerance = 1e-4f;

    // Corners are numbered by their axes' bits: x is bit 0, y bit 1 and z bit 2, as a box's and a view's. Each face by three
    // corners, then each edge by its two ends.
    private static readonly int[] Faces = new int[] { 0, 2, 4, 1, 5, 3, 0, 4, 1, 2, 3, 6, 0, 1, 2, 4, 6, 5 };
    private static readonly int[] Edges = new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };

    /// <summary>Writes the overlap's corners into <paramref name="points"/> (at least <see cref="MaxPoints"/> long); gives how many, none where they don't meet.</summary>
    public static int Clip(ReadOnlySpan<Vector3> corners, in Bounds box, Span<Vector3> points)
    {
        Span<Vector3> boxCorners = stackalloc Vector3[8];
        for (int index = 0; index < boxCorners.Length; index++)
        {
            boxCorners[index] = Corner(box, index);
        }

        Span<Vector4> hullPlanes = stackalloc Vector4[6];
        Span<Vector4> boxPlanes = stackalloc Vector4[6];
        FindPlanes(corners, hullPlanes);
        FindPlanes(boxCorners, boxPlanes);
        int count = AddInside(corners, hullPlanes, boxPlanes, points, 0);
        return AddInside(boxCorners, boxPlanes, hullPlanes, points, count);
    }

    /// <summary>The box's corner by its axes' bits.</summary>
    public static Vector3 Corner(in Bounds box, int index)
    {
        float x = box.Min.X;
        float y = box.Min.Y;
        float z = box.Min.Z;
        if ((index & 1) != 0)
        {
            x = box.Max.X;
        }

        if ((index & 2) != 0)
        {
            y = box.Max.Y;
        }

        if ((index & 4) != 0)
        {
            z = box.Max.Z;
        }

        return new Vector3(x, y, z);
    }

    /// <summary>Adds the shape's corners inside the other and where its edges cross the other's faces inside it.</summary>
    private static int AddInside(ReadOnlySpan<Vector3> corners, ReadOnlySpan<Vector4> ownPlanes, ReadOnlySpan<Vector4> otherPlanes, Span<Vector3> points, int count)
    {
        for (int index = 0; index < corners.Length; index++)
        {
            if (IsInside(corners[index], otherPlanes))
            {
                points[count] = corners[index];
                count++;
            }
        }

        for (int edge = 0; edge < Edges.Length; edge += 2)
        {
            Vector3 start = corners[Edges[edge]];
            Vector3 end = corners[Edges[edge + 1]];
            for (int face = 0; face < otherPlanes.Length; face++)
            {
                Vector4 plane = otherPlanes[face];
                float startSide = Side(plane, start);
                float endSide = Side(plane, end);
                if ((startSide < 0) == (endSide < 0))
                {
                    continue;
                }

                float along = startSide / (startSide - endSide);
                Vector3 crossing = Vector3.Lerp(start, end, along);
                if (IsInside(crossing, otherPlanes) && IsInside(crossing, ownPlanes))
                {
                    points[count] = crossing;
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>The planes of the six faces, facing in.</summary>
    private static void FindPlanes(ReadOnlySpan<Vector3> corners, Span<Vector4> planes)
    {
        Vector3 center = Vector3.Zero;
        for (int index = 0; index < corners.Length; index++)
        {
            center += corners[index];
        }

        center /= corners.Length;
        for (int face = 0; face < 6; face++)
        {
            Vector3 first = corners[Faces[face * 3]];
            Vector3 toSecond = corners[Faces[(face * 3) + 1]] - first;
            Vector3 toThird = corners[Faces[(face * 3) + 2]] - first;
            Vector3 cross = Vector3.Cross(toSecond, toThird);
            Vector3 normal = Vector3.Normalize(cross);
            float distance = Vector3.Dot(normal, first);
            Vector4 plane = new Vector4(normal, -distance);
            if (Side(plane, center) < 0)
            {
                plane = -plane;
            }

            planes[face] = plane;
        }
    }

    private static bool IsInside(Vector3 point, ReadOnlySpan<Vector4> planes)
    {
        for (int index = 0; index < planes.Length; index++)
        {
            Vector4 plane = planes[index];
            float distance = MathF.Abs(plane.W);
            float scale = MathF.Max(1, distance);
            if (Side(plane, point) < -Tolerance * scale)
            {
                return false;
            }
        }

        return true;
    }

    private static float Side(Vector4 plane, Vector3 point)
    {
        Vector3 normal = new Vector3(plane.X, plane.Y, plane.Z);
        return Vector3.Dot(normal, point) + plane.W;
    }
}
