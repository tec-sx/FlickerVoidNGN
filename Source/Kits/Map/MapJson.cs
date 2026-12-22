using System.Text.Json.Serialization;
using Straylight.Kits.Map.Markers;

namespace Straylight.Kits.Map;

/// <summary>The kit's generated JSON code, made with the game's rule options.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(MapDefinition))]
[JsonSerializable(typeof(MarkerDefinition))]
internal sealed partial class MapJson : JsonSerializerContext
{
}
