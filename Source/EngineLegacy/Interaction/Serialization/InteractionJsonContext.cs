using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Interaction.Highlights;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Interaction.Locks;
using FlickerVoid.EngineLegacy.Interaction.Prompts;
using FlickerVoid.EngineLegacy.Interaction.Toggles;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Interaction.Serialization;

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
