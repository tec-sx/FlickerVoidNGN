using System.Text.Json.Serialization;

namespace Straylight.Kits.Story;

/// <summary>The kit's generated JSON code, made with the game's rule options.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(QuestDefinition))]
internal sealed partial class StoryJson : JsonSerializerContext
{
}
