using System;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Navigation.Perception;

/// <summary>A perceiver's senses: how far and how wide it sees, how far it hears, where its eyes are, whether walls hide things, how often it looks.</summary>
public struct PerceiverDescription
{
    /// <summary>Metres from its eyes.</summary>
    public float SightRange;

    /// <summary>The whole width of its view across the ground, in radians, about where it faces; a full circle sees all round.</summary>
    public float SightAngle;

    /// <summary>Metres from its place at which it hears a noise of loudness 1; a louder noise is heard as much farther.</summary>
    public float HearingRange;

    /// <summary>How far above its place its eyes are.</summary>
    public float EyeHeight;

    /// <summary>True when what stands between its eyes and a target hides the target.</summary>
    public bool NeedsLineOfSight;

    /// <summary>Seconds between looks; perceivers made together look at different times within it.</summary>
    public float Interval;

    /// <summary>Metres from its eyes within which it sees a target whatever the angle, walls hiding still; 0 for none.</summary>
    public float NearRange;

    /// <summary>It looks only at perceivables of this kind or under it, so a crowd nobody minds costs no rays; none for all.</summary>
    public Tag Notices;

    /// <summary>Seeing ten metres in a third of a circle, hearing fifteen, eyes 1.6 m up, walls hiding, looking five times a second.</summary>
    public static PerceiverDescription Default()
    {
        PerceiverDescription description = new PerceiverDescription();
        description.SightRange = 10;
        description.SightAngle = MathF.Tau / 3;
        description.HearingRange = 15;
        description.EyeHeight = 1.6f;
        description.NeedsLineOfSight = true;
        description.Interval = 0.2f;
        return description;
    }
}
