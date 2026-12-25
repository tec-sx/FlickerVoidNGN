using System;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>A perceiver's own numbers beside its Framework description: how fast it grows sure and calms, what it smells, whom it tells.</summary>
public struct SensesDescription
{
    /// <summary>The whole width of the part of its view it sees best in, in radians, about where it faces.</summary>
    public float FocusAngle;

    /// <summary>How well it sees in the rest, as a share.</summary>
    public float Periphery;

    /// <summary>Metres from which it smells what carries a scent; 0 for no nose.</summary>
    public float SmellRange;

    /// <summary>Seconds until it is sure of one that shows fully right before it.</summary>
    public float NoticeSeconds;

    /// <summary>Seconds it stays as sure as it was once it senses the subject no more.</summary>
    public float HoldSeconds;

    /// <summary>Seconds until one it was sure of is lost.</summary>
    public float LoseSeconds;

    /// <summary>Seconds from sure down to nothing; 0 never calms.</summary>
    public float CalmSeconds;

    /// <summary>Hours of the world's clock it remembers one it knew; 0 never forgets.</summary>
    public float RememberHours;

    /// <summary>Metres within which it tells the others of its circle.</summary>
    public float TellRange;

    /// <summary>Those with the same circle tell each other what they noticed; none tells nobody.</summary>
    public Tag Circle;

    /// <summary>Whether its head turns to what it notices.</summary>
    public bool Watch;

    public static SensesDescription Default()
    {
        SensesDescription description = new SensesDescription();
        description.FocusAngle = MathF.PI / 3;
        description.Periphery = 0.5f;
        description.NoticeSeconds = 1.5f;
        description.HoldSeconds = 2;
        description.LoseSeconds = 3;
        description.CalmSeconds = 20;
        description.RememberHours = 24;
        description.TellRange = 6;
        description.Watch = true;
        return description;
    }
}
