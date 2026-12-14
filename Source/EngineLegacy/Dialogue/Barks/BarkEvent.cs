using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Localization;

namespace FlickerVoid.EngineLegacy.Dialogue.Barks;

/// <summary>Sent when an entity says an ambient line, shown above it for <see cref="Duration"/> seconds.</summary>
public readonly record struct BarkEvent(Entity Speaker, LocalizedText Text, float Duration);
