namespace FlickerVoid.EditorLegacy.Persistence.Layout;

/// <summary>The level's entity a timeline's binding is previewed with: an entity by name, or a part a creation spawned under it.</summary>
public sealed class TimelineStandIn
{
    public string Entity { get; set; } = "";

    /// <summary>The part's id under <see cref="Entity"/>, or empty for the entity itself.</summary>
    public string Part { get; set; } = "";
}
