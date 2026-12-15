namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Where a timeline asked for on a character stands.</summary>
public enum TimelineStatusType : byte
{
    /// <summary>Never asked for, or another was asked for or plays since.</summary>
    None,

    /// <summary>Asked for, starting on the next frame its character is posed.</summary>
    Waiting,

    Playing,

    /// <summary>Played to its end.</summary>
    Ended,

    /// <summary>Cut short or stopped before its end.</summary>
    Cut,

    /// <summary>Never started: its setup has no timeline of the name, its character went, or it plays one that can't be cut.</summary>
    Refused,
}
