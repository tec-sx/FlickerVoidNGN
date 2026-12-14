using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Runtime.Serialization;
using FlickerVoid.EngineLegacy.Story.Knowledge;
using FlickerVoid.EngineLegacy.Story.Quests;

namespace FlickerVoid.EngineLegacy.Story.Serialization;

/// <summary>Source-generated JSON for quests, knowledge, their conditions and effects, and the quest flow nodes.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, Converters = [typeof(TagJsonConverter)])]
[JsonSerializable(typeof(QuestDefinition))]
[JsonSerializable(typeof(QuestStateCondition))]
[JsonSerializable(typeof(SetQuestStateEffect))]
[JsonSerializable(typeof(SetQuestStateNode))]
[JsonSerializable(typeof(CompleteObjectiveNode))]
[JsonSerializable(typeof(WaitForQuestStateNode))]
[JsonSerializable(typeof(SavedQuestFlows))]
[JsonSerializable(typeof(KnowledgeDefinition))]
[JsonSerializable(typeof(KnowsCondition))]
[JsonSerializable(typeof(LearnEffect))]
public sealed partial class StoryJsonContext : JsonSerializerContext;
