using Arch.Core;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>Sent when the offers an interactor is shown change, or are shown again: <see cref="InteractionSystem.GetOffers(Entity)"/> lists them.</summary>
public readonly record struct OffersChangedEvent(Entity Interactor);
