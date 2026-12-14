using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>Sent when another mode comes to the top of an interactor's mode stack.</summary>
public readonly record struct InteractorModeChangedEvent(Entity Interactor, Tag Mode, Tag Previous);
