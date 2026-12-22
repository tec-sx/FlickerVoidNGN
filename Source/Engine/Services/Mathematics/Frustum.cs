using System;
using System.Numerics;

namespace Straylight.Engine.Services.Mathematics;

/// <summary>
/// The six planes around what a view-projection sees, facing in and of unit length, to skip what lies wholly outside a view. Many
/// spheres are tested at once from one array per field, eight at a time with AVX2.
/// </summary>
public readonly struct Frustum
{
    private readonly Vector4 _left;
    private readonly Vector4 _right;
    private readonly Vector4 _bottom;
    private readonly Vector4 _top;
    private readonly Vector4 _near;
    private readonly Vector4 _far;

    /// <summary>The frustum of a view-projection in System.Numerics' row-vector convention with depth from 0 to 1, as cameras and shadow views make.</summary>
    public Frustum(in Matrix4x4 viewProjection)
    {
        Vector4 x = new Vector4(viewProjection.M11, viewProjection.M21, viewProjection.M31, viewProjection.M41);
        Vector4 y = new Vector4(viewProjection.M12, viewProjection.M22, viewProjection.M32, viewProjection.M42);
        Vector4 z = new Vector4(viewProjection.M13, viewProjection.M23, viewProjection.M33, viewProjection.M43);
        Vector4 w = new Vector4(viewProjection.M14, viewProjection.M24, viewProjection.M34, viewProjection.M44);
        _left = Normalize(w + x);
        _right = Normalize(w - x);
        _bottom = Normalize(w + y);
        _top = Normalize(w - y);
        _near = Normalize(z);
        _far = Normalize(w - z);
    }

    /// <summary>Whether any of the box may be in view: false only when it lies wholly outside one of the planes, and for an empty box.</summary>
    public bool Intersects(in Bounds bounds)
    {
        if (bounds.IsEmpty)
        {
            return false;
        }

        return IsInside(in _left, in bounds) && IsInside(in _right, in bounds) && IsInside(in _bottom, in bounds)
            && IsInside(in _top, in bounds) && IsInside(in _near, in bounds) && IsInside(in _far, in bounds);
    }

    /// <summary>
    /// Writes the indices of the spheres that may be in view, in order, and returns how many: the spheres are given as one array per
    /// field, and <paramref name="visible"/> holds at least as many items.
    /// </summary>
    public int CullSpheres(ReadOnlySpan<float> x, ReadOnlySpan<float> y, ReadOnlySpan<float> z, ReadOnlySpan<float> radius, Span<int> visible)
    {
        int count = x.Length;
        if (y.Length < count || z.Length < count || radius.Length < count || visible.Length < count)
        {
            throw new ArgumentException("Every field and the visible list need as many items as x.");
        }

        int written = 0;
        int index = 0;
        int width = Vector<float>.Count;
        if (Vector.IsHardwareAccelerated && count >= width)
        {
            written = CullWide(x, y, z, radius, visible, ref index);
        }

        for (; index < count; index++)
        {
            if (IsSphereInside(x[index], y[index], z[index], radius[index]))
            {
                visible[written] = index;
                written++;
            }
        }

        return written;
    }

    private int CullWide(ReadOnlySpan<float> x, ReadOnlySpan<float> y, ReadOnlySpan<float> z, ReadOnlySpan<float> radius, Span<int> visible, ref int index)
    {
        int width = Vector<float>.Count;
        int last = x.Length - width;
        int written = 0;
        Vector<float> lx = new Vector<float>(_left.X);
        Vector<float> ly = new Vector<float>(_left.Y);
        Vector<float> lz = new Vector<float>(_left.Z);
        Vector<float> lw = new Vector<float>(_left.W);
        Vector<float> rx = new Vector<float>(_right.X);
        Vector<float> ry = new Vector<float>(_right.Y);
        Vector<float> rz = new Vector<float>(_right.Z);
        Vector<float> rw = new Vector<float>(_right.W);
        Vector<float> bx = new Vector<float>(_bottom.X);
        Vector<float> by = new Vector<float>(_bottom.Y);
        Vector<float> bz = new Vector<float>(_bottom.Z);
        Vector<float> bw = new Vector<float>(_bottom.W);
        Vector<float> tx = new Vector<float>(_top.X);
        Vector<float> ty = new Vector<float>(_top.Y);
        Vector<float> tz = new Vector<float>(_top.Z);
        Vector<float> tw = new Vector<float>(_top.W);
        Vector<float> nx = new Vector<float>(_near.X);
        Vector<float> ny = new Vector<float>(_near.Y);
        Vector<float> nz = new Vector<float>(_near.Z);
        Vector<float> nw = new Vector<float>(_near.W);
        Vector<float> fx = new Vector<float>(_far.X);
        Vector<float> fy = new Vector<float>(_far.Y);
        Vector<float> fz = new Vector<float>(_far.Z);
        Vector<float> fw = new Vector<float>(_far.W);
        for (; index <= last; index += width)
        {
            Vector<float> px = new Vector<float>(x.Slice(index));
            Vector<float> py = new Vector<float>(y.Slice(index));
            Vector<float> pz = new Vector<float>(z.Slice(index));
            Vector<float> pr = new Vector<float>(radius.Slice(index));
            Vector<int> inside = Vector.GreaterThanOrEqual((lx * px) + (ly * py) + (lz * pz) + lw + pr, Vector<float>.Zero);
            inside &= Vector.GreaterThanOrEqual((rx * px) + (ry * py) + (rz * pz) + rw + pr, Vector<float>.Zero);
            inside &= Vector.GreaterThanOrEqual((bx * px) + (by * py) + (bz * pz) + bw + pr, Vector<float>.Zero);
            inside &= Vector.GreaterThanOrEqual((tx * px) + (ty * py) + (tz * pz) + tw + pr, Vector<float>.Zero);
            inside &= Vector.GreaterThanOrEqual((nx * px) + (ny * py) + (nz * pz) + nw + pr, Vector<float>.Zero);
            inside &= Vector.GreaterThanOrEqual((fx * px) + (fy * py) + (fz * pz) + fw + pr, Vector<float>.Zero);
            if (Vector.EqualsAll(inside, Vector<int>.Zero))
            {
                continue;
            }

            for (int lane = 0; lane < width; lane++)
            {
                if (inside[lane] != 0)
                {
                    visible[written] = index + lane;
                    written++;
                }
            }
        }

        return written;
    }

    /// <summary>Whether a sphere may be in view: it is not wholly behind any plane.</summary>
    public bool Intersects(Vector3 center, float radius)
    {
        return IsSphereInside(center.X, center.Y, center.Z, radius);
    }

    private bool IsSphereInside(float x, float y, float z, float radius)
    {
        return Distance(in _left, x, y, z) >= -radius && Distance(in _right, x, y, z) >= -radius && Distance(in _bottom, x, y, z) >= -radius
            && Distance(in _top, x, y, z) >= -radius && Distance(in _near, x, y, z) >= -radius && Distance(in _far, x, y, z) >= -radius;
    }

    private static float Distance(in Vector4 plane, float x, float y, float z)
    {
        return (plane.X * x) + (plane.Y * y) + (plane.Z * z) + plane.W;
    }

    /// <summary>Whether the box's corner farthest along the plane's normal is on its inner side.</summary>
    private static bool IsInside(in Vector4 plane, in Bounds bounds)
    {
        float x = bounds.Min.X;
        if (plane.X >= 0)
        {
            x = bounds.Max.X;
        }

        float y = bounds.Min.Y;
        if (plane.Y >= 0)
        {
            y = bounds.Max.Y;
        }

        float z = bounds.Min.Z;
        if (plane.Z >= 0)
        {
            z = bounds.Max.Z;
        }

        return (plane.X * x) + (plane.Y * y) + (plane.Z * z) + plane.W >= 0;
    }

    private static Vector4 Normalize(Vector4 plane)
    {
        Vector3 normal = new Vector3(plane.X, plane.Y, plane.Z);
        float length = normal.Length();
        return plane / length;
    }
}
