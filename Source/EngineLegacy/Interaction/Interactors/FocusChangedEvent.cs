using Arch.Core;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>Sent when an interactor's focus moves, to <see cref="Entity.Null"/> when it lost it; <see cref="Previous"/> is what it had.</summary>
public readonly record struct FocusChangedEvent(Entity Interactor, Entity Target)
{
    public Entity Previous { get; init; } = Entity.Null;
}
