using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Straylight.Engine.Services.Mathematics;

/// <summary>A ball around something, such as a mesh, by its centre and radius: what culling tests, four numbers a row.</summary>
public readonly struct BoundingSphere
{
    public readonly Vector3 Center;
    public readonly float Radius;

    public BoundingSphere(Vector3 center, float radius)
    {
        Center = center;
        Radius = radius;
    }

    /// <summary>The ball through the box's corners.</summary>
    public static BoundingSphere FromBounds(in Bounds bounds)
    {
        if (bounds.IsEmpty)
        {
            return new BoundingSphere(Vector3.Zero, 0);
        }

        Vector3 extents = bounds.Extents;
        return new BoundingSphere(bounds.Center, extents.Length());
    }

    /// <summary>The ball around this one after a matrix moves, turns and scales it: its radius grows by the matrix's largest scale.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public BoundingSphere Transform(in Matrix4x4 matrix)
    {
        Vector3 center = Vector3.Transform(Center, matrix);
        Vector3 right = new Vector3(matrix.M11, matrix.M12, matrix.M13);
        Vector3 up = new Vector3(matrix.M21, matrix.M22, matrix.M23);
        Vector3 forward = new Vector3(matrix.M31, matrix.M32, matrix.M33);
        float scale = MathF.Max(right.LengthSquared(), MathF.Max(up.LengthSquared(), forward.LengthSquared()));
        return new BoundingSphere(center, Radius * MathF.Sqrt(scale));
    }
}
