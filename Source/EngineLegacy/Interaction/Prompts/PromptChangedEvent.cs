using Arch.Core;

namespace FlickerVoid.EngineLegacy.Interaction.Prompts;

/// <summary>Sent when what the interface shows of an interactor's interaction (its <see cref="ActivePrompt"/>) changes.</summary>
public readonly record struct PromptChangedEvent(Entity Interactor);
