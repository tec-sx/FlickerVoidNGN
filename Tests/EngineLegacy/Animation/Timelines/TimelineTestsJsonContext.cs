using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Timelines;

/// <summary>Source-generated JSON for the tests' own effect.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, Converters = [typeof(TagJsonConverter)])]
[JsonSerializable(typeof(CountEffect))]
internal sealed partial class TimelineTestsJsonContext : JsonSerializerContext;
