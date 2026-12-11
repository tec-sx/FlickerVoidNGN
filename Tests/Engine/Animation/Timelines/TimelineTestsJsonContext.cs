using System.Text.Json.Serialization;

using FlickerVoid.Engine.Runtime.Serialization;

namespace FlickerVoid.Engine.Animation.Tests.Timelines;

/// <summary>Source-generated JSON for the tests' own effect.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, Converters = [typeof(TagJsonConverter)])]
[JsonSerializable(typeof(CountEffect))]
internal sealed partial class TimelineTestsJsonContext : JsonSerializerContext;
