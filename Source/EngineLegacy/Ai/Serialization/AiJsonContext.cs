using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Ai.Senses;

namespace FlickerVoid.EngineLegacy.Ai.Serialization;

/// <summary>Source-generated JSON for the AI components scenes hold.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Perception))]
[JsonSerializable(typeof(Perceivable))]
public sealed partial class AiJsonContext : JsonSerializerContext;
