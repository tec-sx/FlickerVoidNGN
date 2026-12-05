namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>What a mark of the Timelines view's preview marks.</summary>
public enum ShotMarkKind
{
    /// <summary>A place a clip names: an entity, a joint or an entity nested under one.</summary>
    Place,

    /// <summary>Where the player stands to use the entity it is played toward.</summary>
    UsePoint,
}
