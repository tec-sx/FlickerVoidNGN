using System.Text.Json;
using System.Text.Json.Serialization;

using Straylight.Engine.Managers.Graphics.Materials;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>Source-generated JSON for the content files the builder reads and writes, with the same rules as the game's files.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    UseStringEnumConverter = true,
    Converters = new System.Type[] { typeof(Vector3JsonConverter) })]
[JsonSerializable(typeof(TextureSettings))]
[JsonSerializable(typeof(ModelImportSettings))]
[JsonSerializable(typeof(ClipFile))]
[JsonSerializable(typeof(CompressionPresetFile))]
[JsonSerializable(typeof(ContentBuildStatus))]
[JsonSerializable(typeof(MasterFile))]
[JsonSerializable(typeof(ShaderParameters))]
public sealed partial class FormatsJsonContext : JsonSerializerContext
{
}
