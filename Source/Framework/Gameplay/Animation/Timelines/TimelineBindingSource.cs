namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Where a timeline's bound entity comes from.</summary>
public enum TimelineBindingSource
{
    /// <summary>The character it is played on, whose setup holds it.</summary>
    Player,

    /// <summary>What it is played toward, as the thing used.</summary>
    Target,

    /// <summary>The loaded entity of the id the binding gives.</summary>
    Named,
}
