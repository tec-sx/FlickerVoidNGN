using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>Sent when an interaction ends, how it ended saying whether it succeeded.</summary>
public readonly record struct InteractionEndedEvent(Entity Interactor, Entity Target, Tag Action, InteractionEnd End)
{
    public bool Succeeded => End == InteractionEnd.Succeeded;

    /// <summary>Why it failed, an <c>Interaction.Cancel.*</c> tag, such as the one given to a cancel; none when it succeeded.</summary>
    public Tag Reason { get; init; }
}
