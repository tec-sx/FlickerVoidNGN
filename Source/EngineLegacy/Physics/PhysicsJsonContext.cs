using System.Text.Json;
using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Physics;

/// <summary>Source-generated JSON for physics components, with the same rules as the runtime's files.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    AllowOutOfOrderMetadataProperties = true,
    Converters = [typeof(Vector3JsonConverter)])]
[JsonSerializable(typeof(RigidBody))]
[JsonSerializable(typeof(StaticBody))]
[JsonSerializable(typeof(WheeledBody))]
public sealed partial class PhysicsJsonContext : JsonSerializerContext;
