namespace Straylight.Framework.Animation.Timelines;

/// <summary>What a timeline's scopes do at its end.</summary>
public enum TimelineEnd
{
    /// <summary>They go back to what played in them before, as each lane's last clip blends out.</summary>
    Return,

    /// <summary>They hold the timeline's last poses until it is stopped, as an actor sitting down stays seated.</summary>
    Hold,

    /// <summary>It starts again with the time left over, its scopes kept, until it is stopped, as a dance goes round.</summary>
    Loop,
}
