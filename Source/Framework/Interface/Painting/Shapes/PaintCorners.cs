using System;
using System.Numerics;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>How far each corner of a box is taken in: more than zero rounds it with that radius, less than zero cuts it straight.</summary>
public struct PaintCorners : IEquatable<PaintCorners>
{
    public float TopLeft;
    public float TopRight;
    public float BottomRight;
    public float BottomLeft;

    public PaintCorners(float all)
    {
        TopLeft = all;
        TopRight = all;
        BottomRight = all;
        BottomLeft = all;
    }

    public PaintCorners(float topLeft, float topRight, float bottomRight, float bottomLeft)
    {
        TopLeft = topLeft;
        TopRight = topRight;
        BottomRight = bottomRight;
        BottomLeft = bottomLeft;
    }

    public readonly bool IsZero
    {
        get
        {
            return TopLeft == 0 && TopRight == 0 && BottomRight == 0 && BottomLeft == 0;
        }
    }

    /// <summary>The corners part of the way from some to others, 0 to 1.</summary>
    public static PaintCorners Mix(in PaintCorners from, in PaintCorners to, float amount)
    {
        Vector4 mixed = Vector4.Lerp(from.ToVector(), to.ToVector(), amount);
        return new PaintCorners(mixed.X, mixed.Y, mixed.Z, mixed.W);
    }

    public readonly Vector4 ToVector()
    {
        return new Vector4(TopLeft, TopRight, BottomRight, BottomLeft);
    }

    public readonly bool Equals(PaintCorners other)
    {
        return ToVector() == other.ToVector();
    }

    public override readonly bool Equals(object? other)
    {
        return other is PaintCorners && Equals((PaintCorners)other);
    }

    public override readonly int GetHashCode()
    {
        return ToVector().GetHashCode();
    }
}
