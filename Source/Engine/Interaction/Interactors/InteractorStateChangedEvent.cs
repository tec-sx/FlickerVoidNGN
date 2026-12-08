using Arch.Core;

namespace FlickerVoid.Engine.Interaction.Interactors;

/// <summary>Sent when an interactor's state changes.</summary>
public readonly record struct InteractorStateChangedEvent(Entity Interactor, InteractorState State);
