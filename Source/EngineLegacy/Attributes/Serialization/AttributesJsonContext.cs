using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Attributes.Checks;
using FlickerVoid.EngineLegacy.Attributes.Modifiers;
using FlickerVoid.EngineLegacy.Attributes.Rules;
using FlickerVoid.EngineLegacy.Attributes.Values;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Attributes.Serialization;

/// <summary>Source-generated JSON for attribute, modifier and check definitions, the attribute conditions and effects, the <c>attributes</c> component and what saves keep.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, Converters = [typeof(TagJsonConverter)])]
[JsonSerializable(typeof(AttributeDefinition))]
[JsonSerializable(typeof(ModifierDefinition))]
[JsonSerializable(typeof(CheckDefinition))]
[JsonSerializable(typeof(AttributeCondition))]
[JsonSerializable(typeof(PassiveCheckCondition))]
[JsonSerializable(typeof(ModifyAttributeEffect))]
[JsonSerializable(typeof(SetAttributeEffect))]
[JsonSerializable(typeof(ApplyModifierEffect))]
[JsonSerializable(typeof(RemoveModifierEffect))]
[JsonSerializable(typeof(AttributeSet))]
[JsonSerializable(typeof(SavedAttributes))]
public sealed partial class AttributesJsonContext : JsonSerializerContext;
