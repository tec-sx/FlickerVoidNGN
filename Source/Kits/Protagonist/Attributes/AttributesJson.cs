using System.Text.Json.Serialization;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;

namespace Straylight.Kits.Attributes;

/// <summary>The kit's generated JSON code, made with the game's rule options.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(AttributeDefinition))]
[JsonSerializable(typeof(ModifierDefinition))]
[JsonSerializable(typeof(CheckDefinition))]
[JsonSerializable(typeof(SheetDefinition))]
internal sealed partial class AttributesJson : JsonSerializerContext
{
}
