using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Story.Tests.Quests;

/// <summary>Source-generated JSON for the tests' own effect.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, Converters = [typeof(TagJsonConverter)])]
[JsonSerializable(typeof(MarkEffect))]
internal sealed partial class QuestSystemTestsJsonContext : JsonSerializerContext;
