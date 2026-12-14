namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// An entity of the level a binding may be previewed with: an entity by its name, or a part a creation spawned, by its placed
/// entity's name and its part id; labelled <c>Door</c>, or <c>Coaching Inn · storey.0.door.4</c> for a part.
/// </summary>
public sealed record TimelineChoice(string Label, string Entity, string Part)
{
    public static TimelineChoice Of(string entity) => new(entity, entity, "");

    public static TimelineChoice Of(string entity, string part) => new($"{entity} · {part}", entity, part);

    public override string ToString() => Label;
}
