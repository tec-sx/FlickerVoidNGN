using System.Text.Json.Serialization;
using Straylight.Kits.Interaction.Interactables;
using Straylight.Kits.Interaction.Interactors;

namespace Straylight.Kits.Interaction;

/// <summary>The kit's generated JSON code, made with the game's rule options.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(InteractableDefinition))]
[JsonSerializable(typeof(InteractorDefinition))]
internal sealed partial class InteractionJson : JsonSerializerContext
{
}
