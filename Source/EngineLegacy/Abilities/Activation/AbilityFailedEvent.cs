using Arch.Core;

using FlickerVoid.EngineLegacy.Abilities.Definitions;
using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Abilities.Activation;

/// <summary>An ability was asked to activate and couldn't, for an <see cref="AbilityFailure"/> reason, with the message its definition gives for it.</summary>
public readonly record struct AbilityFailedEvent(Entity Owner, AbilityDefinition Ability, Tag Reason, LocalizedText Message);
