namespace FlickerVoid.Engine.Animation.Timelines;

/// <summary>
/// A place on a bound entity: where it stands (no place), a joint of its pose, its use point (<c>UsePoint</c>, facing the entity),
/// or the entity of that name nested under it.
/// </summary>
public sealed class TimelinePlace
{
    public const string UsePoint = "UsePoint";

    public string Binding { get; set; } = "";

    public string Place { get; set; } = "";
}
