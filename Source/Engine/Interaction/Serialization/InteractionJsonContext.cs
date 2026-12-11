using System.Text.Json.Serialization;

using FlickerVoid.Engine.Interaction.Highlights;
using FlickerVoid.Engine.Interaction.Interactables;
using FlickerVoid.Engine.Interaction.Interactors;
using FlickerVoid.Engine.Interaction.Locks;
using FlickerVoid.Engine.Interaction.Prompts;
using FlickerVoid.Engine.Interaction.Toggles;
using FlickerVoid.Engine.Runtime.Serialization;

namespace FlickerVoid.Engine.Interaction.Serialization;

/// <summary>Source-generated JSON for interactable, interactor and interface definitions, the interaction conditions, the components scenes hold and what saves keep.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, Converters = [typeof(TagJsonConverter), typeof(Vector3JsonConverter)])]
[JsonSerializable(typeof(InteractableDefinition))]
[JsonSerializable(typeof(InteractorDefinition))]
[JsonSerializable(typeof(InteractionUiSettings))]
[JsonSerializable(typeof(FocusHighlight))]
[JsonSerializable(typeof(InteractionPrompt))]
[JsonSerializable(typeof(InteractorTagsCondition))]
[JsonSerializable(typeof(LockedCondition))]
[JsonSerializable(typeof(Interactable))]
[JsonSerializable(typeof(Interactor))]
[JsonSerializable(typeof(Lockable))]
[JsonSerializable(typeof(Toggle))]
[JsonSerializable(typeof(SavedInteractable))]
[JsonSerializable(typeof(UsePoint))]
[JsonSerializable(typeof(UseSweep))]
public sealed partial class InteractionJsonContext : JsonSerializerContext;
