using System;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>
/// What is left of a box and of all in it: a sweep round its middle, which makes a ring an arc; segments with gaps between them; and
/// the part a wipe has come to.
/// </summary>
public struct PaintCut : IEquatable<PaintCut>
{
    public const float WholeTurn = 360;

    /// <summary>Where the sweep begins and ends, in degrees from the top the way a clock turns.</summary>
    public float SweepFrom;
    public float SweepTo;

    /// <summary>How many segments there are, and how wide the gaps are between them; fewer than two for none.</summary>
    public int Segments;
    public float Gap;

    /// <summary>How far the gaps of segments beside each other lean over, in degrees.</summary>
    public float Lean;
    public PaintSegmentType Way;

    /// <summary>The part shown from 0 to 1, and the way it grows in degrees: 0 to the right, 90 down.</summary>
    public float Reveal;
    public float RevealTurn;

    public static PaintCut CreateWhole()
    {
        PaintCut cut = default;
        cut.SweepTo = WholeTurn;
        cut.Reveal = 1;
        return cut;
    }

    /// <summary>Whether nothing is cut away.</summary>
    public readonly bool IsWhole
    {
        get
        {
            return SweepTo - SweepFrom >= WholeTurn && Segments < 2 && Reveal >= 1;
        }
    }

    /// <summary>The cut part of the way from one to another, 0 to 1; the segments are those of the other.</summary>
    public static PaintCut Mix(in PaintCut from, in PaintCut to, float amount)
    {
        PaintCut mixed = to;
        mixed.SweepFrom = Mix(from.SweepFrom, to.SweepFrom, amount);
        mixed.SweepTo = Mix(from.SweepTo, to.SweepTo, amount);
        mixed.Gap = Mix(from.Gap, to.Gap, amount);
        mixed.Lean = Mix(from.Lean, to.Lean, amount);
        mixed.Reveal = Mix(from.Reveal, to.Reveal, amount);
        if (to.Reveal >= 1)
        {
            // What is whole has no way of its own.
            mixed.RevealTurn = from.RevealTurn;
        }

        return mixed;
    }

    public readonly bool Equals(PaintCut other)
    {
        return SweepFrom == other.SweepFrom
            && SweepTo == other.SweepTo
            && Segments == other.Segments
            && Gap == other.Gap
            && Lean == other.Lean
            && Way == other.Way
            && Reveal == other.Reveal
            && RevealTurn == other.RevealTurn;
    }

    public override readonly bool Equals(object? other)
    {
        return other is PaintCut && Equals((PaintCut)other);
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(SweepFrom, SweepTo, Segments, Gap, Lean, Way, Reveal, RevealTurn);
    }

    private static float Mix(float from, float to, float amount)
    {
        return from + ((to - from) * amount);
    }
}
