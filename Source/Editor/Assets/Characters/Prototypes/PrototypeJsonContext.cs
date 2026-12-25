using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Editor.Assets.Characters.Prototypes;

/// <summary>Source-generated JSON for a prototype's settings: camel case, kinds by name, comments and trailing commas allowed.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(CharacterPrototype))]
public sealed partial class PrototypeJsonContext : JsonSerializerContext
{
}
