using System.Text.Json.Serialization;

namespace Straylight.Kits.Inventory;

/// <summary>The kit's generated JSON code, made with the game's rule options.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(ItemDefinition))]
internal sealed partial class InventoryJson : JsonSerializerContext
{
}
