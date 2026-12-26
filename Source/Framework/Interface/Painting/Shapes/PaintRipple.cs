using System;
using System.Numerics;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A wave that runs out from a point once, moving and lighting what it passes, less the farther it is.</summary>
public struct PaintRipple : IEquatable<PaintRipple>
{
    public Vector2 Middle;

    /// <summary>How far it moves things at most.</summary>
    public float Push;

    /// <summary>How far it runs, and in how many seconds.</summary>
    public float Reach;
    public float Seconds;

    /// <summary>The light on its crests.</summary>
    public PaintColor Color;

    /// <summary>When it began, by the list's own time.</summary>
    public float Start;

    public readonly bool Equals(PaintRipple other)
    {
        return Middle == other.Middle
            && Push == other.Push
            && Reach == other.Reach
            && Seconds == other.Seconds
            && Color == other.Color
            && Start == other.Start;
    }

    public override readonly bool Equals(object? other)
    {
        return other is PaintRipple && Equals((PaintRipple)other);
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(Middle, Push, Reach, Seconds, Color, Start);
    }
}
