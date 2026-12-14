namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// A place on a bound entity: where it stands (no place), where it is reached (<c>Reach</c>, its use point at the height that suits
/// the character reaching it), where the timeline's character stands to use it (<c>Stand</c>), a joint of its pose, or the entity of
/// that name nested under it.
/// </summary>
public sealed class TimelinePlace
{
    /// <summary>The role of the point a character reaches on the entity, its use point or its origin.</summary>
    public const string Reach = "Reach";

    /// <summary>The role of the spot the timeline's character stands on to use the entity, its stance.</summary>
    public const string Stand = "Stand";

    public string Binding { get; set; } = "";

    public string Place { get; set; } = "";
}
