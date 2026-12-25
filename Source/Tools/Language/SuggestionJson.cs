using System.Text.Json.Serialization;

namespace Straylight.Tools.Language;

/// <summary>Writes a name as JSON does.</summary>
[JsonSerializable(typeof(string))]
internal sealed partial class SuggestionJson : JsonSerializerContext
{
}
