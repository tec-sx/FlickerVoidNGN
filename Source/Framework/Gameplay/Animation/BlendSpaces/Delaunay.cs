using System;
using System.Collections.Generic;
using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>
/// Delaunay triangulation of points in a plane and tetrahedralisation of points in space by Bowyer and Watson's method: each point
/// in turn removes the faces whose circumscribed circle or sphere holds it and fills the hole with faces to it. The points lie
/// within the unit square or cube; faces that collapse to no area or volume are left out.
/// </summary>
internal static class Delaunay
{
    /// <summary>The triangles, three point indices each.</summary>
    public static int[] Triangulate(IReadOnlyList<Vector2> points)
    {
        List<Vector2> all = new List<Vector2>(points.Count + 3);
        all.AddRange(points);
        all.Add(new Vector2(-100, -100));
        all.Add(new Vector2(300, -100));
        all.Add(new Vector2(-100, 300));
        int count = points.Count;
        List<int[]> triangles = new List<int[]>();
        triangles.Add(new int[] { count, count + 1, count + 2 });
        List<int[]> standing = new List<int[]>();
        Dictionary<long, int> edges = new Dictionary<long, int>();
        for (int point = 0; point < count; point++)
        {
            Vector2 added = all[point];
            standing.Clear();
            edges.Clear();
            foreach (int[] triangle in triangles)
            {
                if (!InCircle(all, triangle, added))
                {
                    standing.Add(triangle);
                    continue;
                }

                for (int corner = 0; corner < 3; corner++)
                {
                    long from = triangle[corner];
                    long to = triangle[(corner + 1) % 3];
                    long key = (Math.Min(from, to) << 32) | Math.Max(from, to);
                    edges[key] = edges.GetValueOrDefault(key) + 1;
                }
            }

            triangles.Clear();
            triangles.AddRange(standing);
            foreach (KeyValuePair<long, int> edge in edges)
            {
                if (edge.Value == 1)
                {
                    int from = (int)(edge.Key >> 32);
                    int to = (int)(edge.Key & 0xFFFFFFFF);
                    triangles.Add(new int[] { from, to, point });
                }
            }
        }

        List<int> kept = new List<int>();
        foreach (int[] triangle in triangles)
        {
            bool real = triangle[0] < count && triangle[1] < count && triangle[2] < count;
            if (real && HasArea(all, triangle))
            {
                kept.AddRange(triangle);
            }
        }

        return kept.ToArray();
    }

    /// <summary>The tetrahedra, four point indices each.</summary>
    public static int[] Tetrahedralize(IReadOnlyList<Vector3> points)
    {
        List<Vector3> all = new List<Vector3>(points.Count + 4);
        all.AddRange(points);
        all.Add(new Vector3(-100, -100, -100));
        all.Add(new Vector3(500, -100, -100));
        all.Add(new Vector3(-100, 500, -100));
        all.Add(new Vector3(-100, -100, 500));
        int count = points.Count;
        List<int[]> tetrahedra = new List<int[]>();
        tetrahedra.Add(new int[] { count, count + 1, count + 2, count + 3 });
        List<int[]> standing = new List<int[]>();
        Dictionary<long, int> faces = new Dictionary<long, int>();
        Span<int> face = stackalloc int[3];
        for (int point = 0; point < count; point++)
        {
            Vector3 added = all[point];
            standing.Clear();
            faces.Clear();
            foreach (int[] tetrahedron in tetrahedra)
            {
                if (!InSphere(all, tetrahedron, added))
                {
                    standing.Add(tetrahedron);
                    continue;
                }

                for (int left = 0; left < 4; left++)
                {
                    int at = 0;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        if (corner != left)
                        {
                            face[at++] = tetrahedron[corner];
                        }
                    }

                    face.Sort();
                    long key = ((long)face[0] << 42) | ((long)face[1] << 21) | (long)face[2];
                    faces[key] = faces.GetValueOrDefault(key) + 1;
                }
            }

            tetrahedra.Clear();
            tetrahedra.AddRange(standing);
            foreach (KeyValuePair<long, int> found in faces)
            {
                if (found.Value == 1)
                {
                    int a = (int)(found.Key >> 42);
                    int b = (int)((found.Key >> 21) & 0x1FFFFF);
                    int c = (int)(found.Key & 0x1FFFFF);
                    tetrahedra.Add(new int[] { a, b, c, point });
                }
            }
        }

        List<int> kept = new List<int>();
        foreach (int[] tetrahedron in tetrahedra)
        {
            bool real = tetrahedron[0] < count && tetrahedron[1] < count && tetrahedron[2] < count && tetrahedron[3] < count;
            if (real && HasVolume(all, tetrahedron))
            {
                kept.AddRange(tetrahedron);
            }
        }

        return kept.ToArray();
    }

    private static bool HasArea(List<Vector2> points, int[] triangle)
    {
        double area = Orient(points[triangle[0]], points[triangle[1]], points[triangle[2]]);
        return Math.Abs(area) > 1e-12;
    }

    private static bool HasVolume(List<Vector3> points, int[] tetrahedron)
    {
        double volume = Orient(points[tetrahedron[0]], points[tetrahedron[1]], points[tetrahedron[2]], points[tetrahedron[3]]);
        return Math.Abs(volume) > 1e-12;
    }

    /// <summary>Twice the signed area of a triangle: positive when its corners run anticlockwise.</summary>
    private static double Orient(Vector2 a, Vector2 b, Vector2 c)
    {
        return ((double)(a.X - c.X) * (b.Y - c.Y)) - ((double)(a.Y - c.Y) * (b.X - c.X));
    }

    /// <summary>Six times the signed volume of a tetrahedron, as Shewchuk's orient3d.</summary>
    private static double Orient(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Vector3 ad = a - d;
        Vector3 bd = b - d;
        Vector3 cd = c - d;
        return Determinant(ad.X, ad.Y, ad.Z, bd.X, bd.Y, bd.Z, cd.X, cd.Y, cd.Z);
    }

    private static bool InCircle(List<Vector2> points, int[] triangle, Vector2 point)
    {
        Vector2 a = points[triangle[0]];
        Vector2 b = points[triangle[1]];
        Vector2 c = points[triangle[2]];
        double orientation = Orient(a, b, c);
        double ax = a.X - point.X;
        double ay = a.Y - point.Y;
        double bx = b.X - point.X;
        double by = b.Y - point.Y;
        double cx = c.X - point.X;
        double cy = c.Y - point.Y;
        double lift = (((ax * ax) + (ay * ay)) * ((bx * cy) - (cx * by)))
            - (((bx * bx) + (by * by)) * ((ax * cy) - (cx * ay)))
            + (((cx * cx) + (cy * cy)) * ((ax * by) - (bx * ay)));
        return lift * Math.Sign(orientation) > 1e-12;
    }

    private static bool InSphere(List<Vector3> points, int[] tetrahedron, Vector3 point)
    {
        Vector3 a = points[tetrahedron[0]] - point;
        Vector3 b = points[tetrahedron[1]] - point;
        Vector3 c = points[tetrahedron[2]] - point;
        Vector3 d = points[tetrahedron[3]] - point;
        double orientation = Orient(points[tetrahedron[0]], points[tetrahedron[1]], points[tetrahedron[2]], points[tetrahedron[3]]);
        double la = a.LengthSquared();
        double lb = b.LengthSquared();
        double lc = c.LengthSquared();
        double ld = d.LengthSquared();
        double lift = (-la * Determinant(b.X, b.Y, b.Z, c.X, c.Y, c.Z, d.X, d.Y, d.Z))
            + (lb * Determinant(a.X, a.Y, a.Z, c.X, c.Y, c.Z, d.X, d.Y, d.Z))
            - (lc * Determinant(a.X, a.Y, a.Z, b.X, b.Y, b.Z, d.X, d.Y, d.Z))
            + (ld * Determinant(a.X, a.Y, a.Z, b.X, b.Y, b.Z, c.X, c.Y, c.Z));
        return lift * Math.Sign(orientation) > 1e-12;
    }

    private static double Determinant(double a, double b, double c, double d, double e, double f, double g, double h, double i)
    {
        return (a * ((e * i) - (f * h))) - (b * ((d * i) - (f * g))) + (c * ((d * h) - (e * g)));
    }
}
