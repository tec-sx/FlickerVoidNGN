using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Ui.Stages;

namespace FlickerVoid.EngineLegacy.Ui.Serialization;

/// <summary>Source-generated JSON for the interface's scene components.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Turntable))]
public sealed partial class UiJsonContext : JsonSerializerContext;
