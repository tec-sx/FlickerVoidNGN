using System;
using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>
/// Weights of a point among the corners of a segment, triangle or tetrahedron, its barycentric coordinates, and the nearest place
/// to a point on a corner, segment or triangle with its weights there. Points have up to three coordinates, the unused ones 0.
/// </summary>
internal static class Simplex
{
    /// <summary>
    /// The point's weights among the corners of a simplex spanning <paramref name="dimensions"/> axes, one corner more than the
    /// axes; false for a simplex with no length, area or volume.
    /// </summary>
    public static bool Weigh(ReadOnlySpan<Vector3> corners, int dimensions, Vector3 point, Span<double> weights)
    {
        switch (dimensions)
        {
            case 1:
                return WeighSegment(corners[0].X, corners[1].X, point.X, weights);
            case 2:
                return WeighTriangle(corners[0], corners[1], corners[2], point, weights);
            default:
                return WeighTetrahedron(corners, point, weights);
        }
    }

    /// <summary>
    /// The squared distance from the point to the nearest place on a facet of a simplex spanning <paramref name="dimensions"/>
    /// axes, which has as many corners as there are axes, and the corners' weights at that place.
    /// </summary>
    public static double Nearest(ReadOnlySpan<Vector3> corners, int dimensions, Vector3 point, Span<double> weights)
    {
        switch (dimensions)
        {
            case 1:
                weights[0] = 1;
                return Squared(point.X - corners[0].X);
            case 2:
                return NearestOnSegment(corners[0], corners[1], point, weights);
            default:
                return NearestOnTriangle(corners[0], corners[1], corners[2], point, weights);
        }
    }

    /// <summary>The volume of a simplex, or its area or length, signed by the order of its corners.</summary>
    public static double Size(ReadOnlySpan<Vector3> corners, int dimensions)
    {
        switch (dimensions)
        {
            case 1:
                return (double)corners[1].X - corners[0].X;
            case 2:
                return Cross(corners[1] - corners[0], corners[2] - corners[0]);
            default:
                return Determinant(corners[1] - corners[0], corners[2] - corners[0], corners[3] - corners[0]);
        }
    }

    private static bool WeighSegment(float a, float b, float point, Span<double> weights)
    {
        double length = (double)b - a;
        if (Math.Abs(length) < 1e-12)
        {
            return false;
        }

        double along = (point - (double)a) / length;
        weights[0] = 1 - along;
        weights[1] = along;
        return true;
    }

    private static bool WeighTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 point, Span<double> weights)
    {
        double area = Cross(b - a, c - a);
        if (Math.Abs(area) < 1e-12)
        {
            return false;
        }

        double towardB = Cross(point - a, c - a) / area;
        double towardC = Cross(b - a, point - a) / area;
        weights[0] = 1 - towardB - towardC;
        weights[1] = towardB;
        weights[2] = towardC;
        return true;
    }

    private static bool WeighTetrahedron(ReadOnlySpan<Vector3> corners, Vector3 point, Span<double> weights)
    {
        Vector3 a = corners[0];
        Vector3 ab = corners[1] - a;
        Vector3 ac = corners[2] - a;
        Vector3 ad = corners[3] - a;
        Vector3 ap = point - a;
        double volume = Determinant(ab, ac, ad);
        if (Math.Abs(volume) < 1e-12)
        {
            return false;
        }

        double towardB = Determinant(ap, ac, ad) / volume;
        double towardC = Determinant(ab, ap, ad) / volume;
        double towardD = Determinant(ab, ac, ap) / volume;
        weights[0] = 1 - towardB - towardC - towardD;
        weights[1] = towardB;
        weights[2] = towardC;
        weights[3] = towardD;
        return true;
    }

    private static double NearestOnSegment(Vector3 a, Vector3 b, Vector3 point, Span<double> weights)
    {
        Vector3 ab = b - a;
        double length = Dot(ab, ab);
        double along = 0;
        if (length > 1e-24)
        {
            double projected = Dot(point - a, ab);
            along = Math.Clamp(projected / length, 0, 1);
        }

        weights[0] = 1 - along;
        weights[1] = along;
        double x = a.X + (along * ab.X) - point.X;
        double y = a.Y + (along * ab.Y) - point.Y;
        double z = a.Z + (along * ab.Z) - point.Z;
        return (x * x) + (y * y) + (z * z);
    }

    /// <summary>The nearest place on a triangle by the regions around its corners and edges, after Ericson's Real-Time Collision Detection, 5.1.5.</summary>
    private static double NearestOnTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 point, Span<double> weights)
    {
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 ap = point - a;
        double d1 = Dot(ab, ap);
        double d2 = Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0)
        {
            return Place(a, b, c, point, 1, 0, 0, weights);
        }

        Vector3 bp = point - b;
        double d3 = Dot(ab, bp);
        double d4 = Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3)
        {
            return Place(a, b, c, point, 0, 1, 0, weights);
        }

        double vc = (d1 * d4) - (d3 * d2);
        if (vc <= 0 && d1 >= 0 && d3 <= 0)
        {
            double along = d1 / (d1 - d3);
            return Place(a, b, c, point, 1 - along, along, 0, weights);
        }

        Vector3 cp = point - c;
        double d5 = Dot(ab, cp);
        double d6 = Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6)
        {
            return Place(a, b, c, point, 0, 0, 1, weights);
        }

        double vb = (d5 * d2) - (d1 * d6);
        if (vb <= 0 && d2 >= 0 && d6 <= 0)
        {
            double along = d2 / (d2 - d6);
            return Place(a, b, c, point, 1 - along, 0, along, weights);
        }

        double va = (d3 * d6) - (d5 * d4);
        if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0)
        {
            double along = (d4 - d3) / ((d4 - d3) + (d5 - d6));
            return Place(a, b, c, point, 0, 1 - along, along, weights);
        }

        double whole = va + vb + vc;
        double v = vb / whole;
        double w = vc / whole;
        return Place(a, b, c, point, 1 - v - w, v, w, weights);
    }

    private static double Place(Vector3 a, Vector3 b, Vector3 c, Vector3 point, double u, double v, double w, Span<double> weights)
    {
        weights[0] = u;
        weights[1] = v;
        weights[2] = w;
        double x = (u * a.X) + (v * b.X) + (w * c.X) - point.X;
        double y = (u * a.Y) + (v * b.Y) + (w * c.Y) - point.Y;
        double z = (u * a.Z) + (v * b.Z) + (w * c.Z) - point.Z;
        return (x * x) + (y * y) + (z * z);
    }

    private static double Squared(double value)
    {
        return value * value;
    }

    private static double Dot(Vector3 a, Vector3 b)
    {
        return ((double)a.X * b.X) + ((double)a.Y * b.Y) + ((double)a.Z * b.Z);
    }

    /// <summary>The z of the cross product of two vectors in the plane of the first two axes: twice the area they span, signed.</summary>
    private static double Cross(Vector3 a, Vector3 b)
    {
        return ((double)a.X * b.Y) - ((double)a.Y * b.X);
    }

    private static double Determinant(Vector3 a, Vector3 b, Vector3 c)
    {
        return ((double)a.X * (((double)b.Y * c.Z) - ((double)b.Z * c.Y)))
            - ((double)a.Y * (((double)b.X * c.Z) - ((double)b.Z * c.X)))
            + ((double)a.Z * (((double)b.X * c.Y) - ((double)b.Y * c.X)));
    }
}
