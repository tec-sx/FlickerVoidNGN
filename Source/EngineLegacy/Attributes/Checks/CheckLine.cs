using FlickerVoid.EngineLegacy.Gameplay.Localization;

namespace FlickerVoid.EngineLegacy.Attributes.Checks;

/// <summary>One part of a check's total, for the interface: the attribute, a bonus or the roll.</summary>
public readonly record struct CheckLine(LocalizedText Label, int Value);
