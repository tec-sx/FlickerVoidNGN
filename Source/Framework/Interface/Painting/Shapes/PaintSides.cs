using System;
using System.Numerics;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A length for each side of a box.</summary>
public struct PaintSides : IEquatable<PaintSides>
{
    public float Left;
    public float Top;
    public float Right;
    public float Bottom;

    public PaintSides(float all)
    {
        Left = all;
        Top = all;
        Right = all;
        Bottom = all;
    }

    public PaintSides(float left, float top, float right, float bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    public readonly bool IsZero
    {
        get
        {
            return Left == 0 && Top == 0 && Right == 0 && Bottom == 0;
        }
    }

    /// <summary>The lengths part of the way from some to others, 0 to 1.</summary>
    public static PaintSides Mix(in PaintSides from, in PaintSides to, float amount)
    {
        Vector4 mixed = Vector4.Lerp(from.ToVector(), to.ToVector(), amount);
        return new PaintSides(mixed.X, mixed.Y, mixed.Z, mixed.W);
    }

    public readonly Vector4 ToVector()
    {
        return new Vector4(Left, Top, Right, Bottom);
    }

    public readonly bool Equals(PaintSides other)
    {
        return ToVector() == other.ToVector();
    }

    public override readonly bool Equals(object? other)
    {
        return other is PaintSides && Equals((PaintSides)other);
    }

    public override readonly int GetHashCode()
    {
        return ToVector().GetHashCode();
    }
}
