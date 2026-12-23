using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>What one perceiver has in mind about one subject: what it believes, never read back from the truth.</summary>
public struct AwarenessRecord
{
    public Entity Perceiver;

    /// <summary>None for a noise nobody is known to have made, which is kept by its kind.</summary>
    public Entity Subject;

    /// <summary>Who told it; none when it sensed the subject itself.</summary>
    public Entity From;

    /// <summary>The subject's perceivable kind, or the noise's.</summary>
    public Tag Kind;

    /// <summary>Where it believes the subject to be: where it last sensed it.</summary>
    public Vector3 Point;

    /// <summary>How sure it is, from 0 to 1: the meter a player is shown.</summary>
    public float Level;

    /// <summary>How clearly it was sensed last, from 0 to 1.</summary>
    public float Strength;

    /// <summary>The seconds of the senses' time since then.</summary>
    public float Unsensed;

    /// <summary>When that was by the world's clock, in hours since its first midnight.</summary>
    public double Hours;

    /// <summary>The marks witnessed on it, bit i for the settings' mark i.</summary>
    public ulong Marks;
    public AwarenessType Stage;
    public SenseType Sense;

    /// <summary>0 from its own senses, 1 told by one who sensed it, 2 at second hand.</summary>
    public byte Hops;

    /// <summary>It was sure once, so it knows who or what this is.</summary>
    public bool IsKnown;

    /// <summary>It neither calms nor forgets (<see cref="AwarenessTable.Keep"/>).</summary>
    public bool IsKept;

    /// <summary>Sensed in the last pass, by any sense and by sight.</summary>
    public bool IsSensed;
    public bool IsSeen;

    // Sure of it and not yet told that it was lost.
    internal bool IsFollowed;
}
