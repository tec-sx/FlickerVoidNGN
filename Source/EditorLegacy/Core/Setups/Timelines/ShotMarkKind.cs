namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>What a mark of the Timelines view's preview marks.</summary>
public enum ShotMarkKind
{
    /// <summary>A place a clip names: an entity, a joint or an entity nested under one.</summary>
    Place,

    /// <summary>The point of what the timeline is played toward that is touched, turned the way it is reached into.</summary>
    Reach,

    /// <summary>Where the player stands to use it, turned the way it faces.</summary>
    Stand,
}
