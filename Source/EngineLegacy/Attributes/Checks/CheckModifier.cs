using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Localization;

namespace FlickerVoid.EngineLegacy.Attributes.Checks;

/// <summary>A bonus to a check that applies when its conditions pass, the way interaction offers gate themselves.</summary>
public sealed class CheckModifier
{
    public LocalizedText Label { get; set; } = new();

    public ConditionSet Conditions { get; set; } = new();

    public int Bonus { get; set; }
}
