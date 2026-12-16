using System.Text.Json.Serialization;

namespace Straylight.Kits.Map;

/// <summary>The kit's generated JSON code, made with the game's rule options.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(MapDefinition))]
[JsonSerializable(typeof(MarkerDefinition))]
internal sealed partial class MapJson : JsonSerializerContext
{
}
