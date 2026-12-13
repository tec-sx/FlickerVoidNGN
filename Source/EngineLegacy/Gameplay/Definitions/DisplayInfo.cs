using FlickerVoid.EngineLegacy.Gameplay.Localization;

namespace FlickerVoid.EngineLegacy.Gameplay.Definitions;

/// <summary>What the player sees for a definition: its texts, and the picture the game's interface draws for it.</summary>
public sealed class DisplayInfo
{
    public LocalizedText Name { get; set; } = new();

    public LocalizedText ShortDescription { get; set; } = new();

    public LocalizedText LongDescription { get; set; } = new();

    /// <summary>The name of the picture the game's interface draws for it, such as <c>Stein</c>; empty for none.</summary>
    public string Icon { get; set; } = string.Empty;
}
