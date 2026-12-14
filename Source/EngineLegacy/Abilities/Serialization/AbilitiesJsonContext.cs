using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Abilities.Activation;
using FlickerVoid.EngineLegacy.Abilities.Costs;
using FlickerVoid.EngineLegacy.Abilities.Definitions;
using FlickerVoid.EngineLegacy.Abilities.Rules;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Abilities.Serialization;

/// <summary>Source-generated JSON for ability, ability set and tag relationship definitions, the costs, the ability rules and the <c>abilities</c> component.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, Converters = [typeof(TagJsonConverter)])]
[JsonSerializable(typeof(AbilityDefinition))]
[JsonSerializable(typeof(AbilitySetDefinition))]
[JsonSerializable(typeof(AbilityTagRelationshipsDefinition))]
[JsonSerializable(typeof(AttributeCost))]
[JsonSerializable(typeof(ActivateAbilityEffect))]
[JsonSerializable(typeof(SendGameplayEventEffect))]
[JsonSerializable(typeof(CanActivateAbilityCondition))]
[JsonSerializable(typeof(GrantedAbilities))]
public sealed partial class AbilitiesJsonContext : JsonSerializerContext;
