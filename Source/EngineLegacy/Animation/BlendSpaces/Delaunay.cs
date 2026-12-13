using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.BlendSpaces;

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
        List<Vector2> all = [.. points, new Vector2(-100, -100), new Vector2(300, -100), new Vector2(-100, 300)];
        int count = points.Count;
        List<int[]> triangles = [[count, count + 1, count + 2]];
        for (int point = 0; point < count; point++)
        {
            Vector2 added = all[point];
            List<int[]> holed = triangles.FindAll(triangle => InCircle(all, triangle, added));
            Dictionary<(int, int), int> edges = [];
            foreach (int[] triangle in holed)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    int from = triangle[corner];
                    int to = triangle[(corner + 1) % 3];
                    (int, int) key = from < to ? (from, to) : (to, from);
                    edges[key] = edges.GetValueOrDefault(key) + 1;
                }
            }

            triangles.RemoveAll(holed.Contains);
            foreach (((int from, int to), int uses) in edges)
            {
                if (uses == 1)
                {
                    triangles.Add([from, to, point]);
                }
            }
        }

        List<int> kept = [];
        foreach (int[] triangle in triangles)
        {
            bool real = triangle[0] < count && triangle[1] < count && triangle[2] < count;
            if (real && HasArea(all, triangle))
            {
                kept.AddRange(triangle);
            }
        }

        return [.. kept];
    }

    /// <summary>The tetrahedra, four point indices each.</summary>
    public static int[] Tetrahedralize(IReadOnlyList<Vector3> points)
    {
        List<Vector3> all = [.. points, new Vector3(-100, -100, -100), new Vector3(500, -100, -100), new Vector3(-100, 500, -100), new Vector3(-100, -100, 500)];
        int count = points.Count;
        List<int[]> tetrahedra = [[count, count + 1, count + 2, count + 3]];
        for (int point = 0; point < count; point++)
        {
            Vector3 added = all[point];
            List<int[]> holed = tetrahedra.FindAll(tetrahedron => InSphere(all, tetrahedron, added));
            Dictionary<(int, int, int), int> faces = [];
            foreach (int[] tetrahedron in holed)
            {
                for (int left = 0; left < 4; left++)
                {
                    int[] face = [.. tetrahedron.Where((_, corner) => corner != left)];
                    Array.Sort(face);
                    (int, int, int) key = (face[0], face[1], face[2]);
                    faces[key] = faces.GetValueOrDefault(key) + 1;
                }
            }

            tetrahedra.RemoveAll(holed.Contains);
            foreach (((int a, int b, int c), int uses) in faces)
            {
                if (uses == 1)
                {
                    tetrahedra.Add([a, b, c, point]);
                }
            }
        }

        List<int> kept = [];
        foreach (int[] tetrahedron in tetrahedra)
        {
            bool real = tetrahedron.All(corner => corner < count);
            if (real && HasVolume(all, tetrahedron))
            {
                kept.AddRange(tetrahedron);
            }
        }

        return [.. kept];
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
