using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Curves;
using FlickerVoid.EngineLegacy.Runtime.Greyboxes;
using FlickerVoid.EngineLegacy.Runtime.Localization;
using FlickerVoid.EngineLegacy.Runtime.Saves;
using FlickerVoid.EngineLegacy.Runtime.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Solids;

namespace FlickerVoid.EngineLegacy.Runtime.Serialization;

/// <summary>Source-generated JSON for the runtime's files: comments and trailing commas allowed, unknown properties rejected.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    Converters = [typeof(Vector3JsonConverter), typeof(QuaternionJsonConverter)])]
[JsonSerializable(typeof(SceneData))]
[JsonSerializable(typeof(EntityTemplateFile))]
[JsonSerializable(typeof(Transform))]
[JsonSerializable(typeof(Saveable))]
[JsonSerializable(typeof(Greybox))]
[JsonSerializable(typeof(Traveller))]
[JsonSerializable(typeof(SolidMesh))]
[JsonSerializable(typeof(Curve))]
[JsonSerializable(typeof(ColorCurve))]
[JsonSerializable(typeof(StringTable))]
[JsonSerializable(typeof(JsonObject))]
[JsonSerializable(typeof(ContentBuildStatus))]
public sealed partial class RuntimeJsonContext : JsonSerializerContext;
