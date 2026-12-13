using FlickerVoid.EngineLegacy.Gameplay.Localization;

namespace FlickerVoid.EngineLegacy.Dialogue.Conversations;

/// <summary>An option shown to the player; <see cref="Index"/> is what <see cref="DialogueSystem.Choose"/> takes.</summary>
public readonly record struct DialogueChoice(int Index, LocalizedText Text, bool Available, LocalizedText LockedReason);
