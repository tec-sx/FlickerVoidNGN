using System.Text.Json;
using System.Text.Json.Serialization;

using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Runtime.Serialization;

namespace FlickerVoid.Engine.Animation.Serialization;

/// <summary>Source-generated JSON for the animation files and components: comments and trailing commas allowed, unknown properties rejected.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    UseStringEnumConverter = true,
    Converters = [typeof(Vector3JsonConverter), typeof(QuaternionJsonConverter)])]
[JsonSerializable(typeof(SkeletonFile))]
[JsonSerializable(typeof(ClipFile))]
[JsonSerializable(typeof(MeshAnimator))]
public sealed partial class AnimationJsonContext : JsonSerializerContext;
