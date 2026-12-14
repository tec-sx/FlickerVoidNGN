using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Abilities.Activation;

/// <summary>
/// A tagged event sent to an entity's abilities, in place of a Gameplay Event: it activates the abilities it triggers and reaches the
/// running ones, carrying who caused it and what it is about, such as the interactable an offer was used on.
/// </summary>
public readonly record struct GameplayEvent(Tag Event, Entity Instigator, Entity Target);
