using Straylight.Extensions.Senses.Awareness;

namespace Straylight.Extensions.Senses.Probing;

/// <summary>What one perceiver would notice of a stand-in at a place: how it is lit, seen and heard there, and what that would come to.</summary>
public struct Notice
{
    /// <summary>How light the place is to a look, from 0 to 1.</summary>
    public float Light;

    /// <summary>Whether the place is in the perceiver's view, and whether something solid stands before it.</summary>
    public bool IsInView;
    public bool IsHidden;

    /// <summary>Whether what it wears, not the light, keeps it from being known there.</summary>
    public bool IsMasked;

    /// <summary>How strongly it is seen, from 0 to 1; 0 for one not seen at all.</summary>
    public float Seen;

    /// <summary>The highest stage that looking alone brings.</summary>
    public AwarenessType Stage;

    /// <summary>Seconds of looking for a level of 1: a stage comes at its share of them.</summary>
    public float Seconds;

    /// <summary>How clearly one step is heard, from 0 to 1, how far its sound goes, in metres, and what level each step adds.</summary>
    public float Heard;
    public float Way;
    public float StepLevel;
}
