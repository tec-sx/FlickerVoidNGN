using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Abilities.Definitions;

/// <summary>What the player is told when the ability fails for a reason.</summary>
public sealed class AbilityFailureMessage
{
    public Tag Reason { get; set; }

    public LocalizedText Text { get; set; } = new();
}
