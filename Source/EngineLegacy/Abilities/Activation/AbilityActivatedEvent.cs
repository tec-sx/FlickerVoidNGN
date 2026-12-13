using Arch.Core;

using FlickerVoid.EngineLegacy.Abilities.Definitions;

namespace FlickerVoid.EngineLegacy.Abilities.Activation;

/// <summary>An ability activated, with its costs paid; systems that give it behaviour start here and end it with <see cref="AbilitySystem.End"/>.</summary>
public readonly record struct AbilityActivatedEvent(Entity Owner, AbilityDefinition Ability, Entity Target)
{
    /// <summary>The gameplay event that triggered it; none when an input, rule or system activated it.</summary>
    public GameplayEvent Event { get; init; }
}
