using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Platform.Input.Gestures;

namespace FlickerVoid.EngineLegacy.Platform.Serialization;

/// <summary>Source-generated JSON for input maps and gestures, keys and buttons by name.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(InputMap))]
[JsonSerializable(typeof(Gesture))]
public sealed partial class PlatformJsonContext : JsonSerializerContext;
