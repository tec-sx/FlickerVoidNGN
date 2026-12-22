using System.Numerics;
using Straylight.Framework.Gameplay.Physics.Shapes;

namespace Straylight.Framework.Gameplay.Physics.Tests;

/// <summary>Reads triangle lists the surface tests get: which way faces turn, the highest point, the area facing up.</summary>
public static class SurfaceTestsBuilder
{
    /// <summary>True when every triangle faces away from the point given, inside the solid.</summary>
    public static bool FacesTurnOutward(TriangleList triangles, Vector3 middle)
    {
        for (int t = 0; t < triangles.TriangleCount; t++)
        {
            Vector3 a = triangles.GetPoint(triangles.Indices[t * 3]);
            Vector3 b = triangles.GetPoint(triangles.Indices[t * 3 + 1]);
            Vector3 c = triangles.GetPoint(triangles.Indices[t * 3 + 2]);
            Vector3 normal = Vector3.Cross(b - a, c - a);
            Vector3 centre = (a + b + c) / 3;
            Vector3 outward = centre - middle;
            if (Vector3.Dot(normal, outward) <= 0)
            {
                return false;
            }
        }

        return true;
    }

    public static Vector3 HighestPoint(TriangleList triangles)
    {
        Vector3 highest = new Vector3(float.MinValue);
        for (int i = 0; i < triangles.PointCount; i++)
        {
            Vector3 point = triangles.GetPoint(i);
            if (point.Y > highest.Y)
            {
                highest = point;
            }
        }

        return highest;
    }

    /// <summary>The area of the triangles facing up, as seen from above.</summary>
    public static float UpFacingArea(TriangleList triangles)
    {
        float area = 0;
        for (int t = 0; t < triangles.TriangleCount; t++)
        {
            Vector3 a = triangles.GetPoint(triangles.Indices[t * 3]);
            Vector3 b = triangles.GetPoint(triangles.Indices[t * 3 + 1]);
            Vector3 c = triangles.GetPoint(triangles.Indices[t * 3 + 2]);
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.Y > 0)
            {
                area += normal.Y * 0.5f;
            }
        }

        return area;
    }
}
