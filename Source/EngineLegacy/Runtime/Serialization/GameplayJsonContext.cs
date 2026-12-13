using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;

namespace FlickerVoid.EngineLegacy.Runtime.Serialization;

/// <summary>Source-generated JSON for the gameplay rules data files hold: condition sets, effect lists and the fact conditions and effects.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(ConditionSet))]
[JsonSerializable(typeof(EffectList))]
[JsonSerializable(typeof(FactCondition))]
[JsonSerializable(typeof(FactEffect))]
[JsonSerializable(typeof(GroupCondition))]
public sealed partial class GameplayJsonContext : JsonSerializerContext;
