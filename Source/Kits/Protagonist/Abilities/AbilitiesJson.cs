using System.Text.Json.Serialization;

namespace Straylight.Kits.Abilities;

/// <summary>The kit's generated JSON code, made with the game's rule options.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(AbilityDefinition))]
internal sealed partial class AbilitiesJson : JsonSerializerContext
{
}
