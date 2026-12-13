using FlickerVoid.EngineLegacy.Gameplay.Localization;

namespace FlickerVoid.EngineLegacy.Runtime.Saves;

/// <summary>What a save slot shows before it is loaded.</summary>
public sealed class SaveMetadata
{
    /// <summary>The <see cref="SaveGame.CurrentVersion"/> the save was written with; newer saves don't load.</summary>
    public int Version { get; set; }

    public string Slot { get; set; } = "";

    public SaveKind Kind { get; set; }

    public DateTimeOffset Timestamp { get; set; }

    public TimeSpan PlayTime { get; set; }

    /// <summary>The day of the game's clock when it was saved.</summary>
    public int Day { get; set; }

    /// <summary>The hour of the game's clock when it was saved.</summary>
    public double Hour { get; set; }

    /// <summary>What the save is about, such as the quest followed, which the game tells as the save is written (<see cref="SaveSystem.Describing"/>).</summary>
    public LocalizedText Title { get; set; } = new();

    /// <summary>A line under the title, such as where the game was saved.</summary>
    public LocalizedText Line { get; set; } = new();
}
