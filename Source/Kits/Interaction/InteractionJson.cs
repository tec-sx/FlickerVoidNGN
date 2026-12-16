using System.Text.Json.Serialization;

namespace Straylight.Kits.Interaction;

/// <summary>The kit's generated JSON code, made with the game's rule options.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(InteractableDefinition))]
[JsonSerializable(typeof(InteractorDefinition))]
internal sealed partial class InteractionJson : JsonSerializerContext
{
}
