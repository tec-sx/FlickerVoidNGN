using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Platform.Input;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>An input of an interactor's: a press starts the focused interactable's offer for it, and while one is under way its gesture follows the input.</summary>
public readonly record struct InteractionInput(Entity Interactor, Tag Input, InputPhase Phase);
