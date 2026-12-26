using System;
using System.Numerics;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>Light or shadow round a shape, strongest at its edge and gone at its reach; or inside a box's edge, over what fills it.</summary>
public struct PaintGlow : IEquatable<PaintGlow>
{
    /// <summary>How far from the shape's place it lies, as a shadow does.</summary>
    public Vector2 Offset;
    public float Reach;
    public PaintColor Color;
    public bool IsInside;

    /// <summary>The glow part of the way from one to another, 0 to 1.</summary>
    public static PaintGlow Mix(in PaintGlow from, in PaintGlow to, float amount)
    {
        PaintGlow mixed = to;
        mixed.Offset = Vector2.Lerp(from.Offset, to.Offset, amount);
        mixed.Reach = from.Reach + ((to.Reach - from.Reach) * amount);
        mixed.Color = PaintColor.Mix(from.Color, to.Color, amount);
        if (to.Color.Alpha == 0)
        {
            mixed.IsInside = from.IsInside;
        }

        return mixed;
    }

    public readonly bool Equals(PaintGlow other)
    {
        return Offset == other.Offset && Reach == other.Reach && Color == other.Color && IsInside == other.IsInside;
    }

    public override readonly bool Equals(object? other)
    {
        return other is PaintGlow && Equals((PaintGlow)other);
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(Offset, Reach, Color, IsInside);
    }
}
