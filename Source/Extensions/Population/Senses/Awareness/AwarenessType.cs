namespace Straylight.Extensions.Senses.Awareness;

/// <summary>How far a perceiver is with a subject, in the order it gets there.</summary>
public enum AwarenessType : byte
{
    None,

    /// <summary>Something is there: a glance.</summary>
    Curious,

    /// <summary>Worth going to look at.</summary>
    Suspicious,

    /// <summary>It knows who or what it is.</summary>
    Sure,
}
