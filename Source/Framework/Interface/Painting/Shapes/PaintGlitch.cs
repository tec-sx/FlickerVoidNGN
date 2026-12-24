using System;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A picture that comes in badly: slices of it slip sideways, other ones ten times a second, and its colours come apart.</summary>
public struct PaintGlitch : IEquatable<PaintGlitch>
{
    /// <summary>How far a slice slips at most.</summary>
    public float Slip;

    /// <summary>How high the lowest slices are.</summary>
    public float Slice;

    /// <summary>How far red and blue lie from their place at most, each to its side.</summary>
    public float Split;

    /// <summary>Whether it leaves everything where it is.</summary>
    public readonly bool IsNone
    {
        get
        {
            return Slip <= 0 && Split <= 0;
        }
    }

    /// <summary>The glitch part of the way from one to another, 0 to 1.</summary>
    public static PaintGlitch Mix(in PaintGlitch from, in PaintGlitch to, float amount)
    {
        PaintGlitch mixed = to;
        mixed.Slip = from.Slip + ((to.Slip - from.Slip) * amount);
        mixed.Split = from.Split + ((to.Split - from.Split) * amount);
        if (to.IsNone)
        {
            mixed.Slice = from.Slice;
        }

        return mixed;
    }

    public readonly bool Equals(PaintGlitch other)
    {
        return Slip == other.Slip && Slice == other.Slice && Split == other.Split;
    }

    public override readonly bool Equals(object? other)
    {
        return other is PaintGlitch && Equals((PaintGlitch)other);
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(Slip, Slice, Split);
    }
}
