using System.Text.Json.Serialization;

namespace Straylight.Kits.Dialogue;

/// <summary>The kit's generated JSON code, made with the game's rule options.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(SpeakerDefinition))]
[JsonSerializable(typeof(LineNode))]
[JsonSerializable(typeof(ChoiceNode))]
internal sealed partial class DialogueJson : JsonSerializerContext
{
}
