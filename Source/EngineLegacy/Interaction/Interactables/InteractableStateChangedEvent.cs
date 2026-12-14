using Arch.Core;

namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>Sent when an interactable's state changes.</summary>
public readonly record struct InteractableStateChangedEvent(Entity Interactable, InteractableState State, InteractableState Previous);
