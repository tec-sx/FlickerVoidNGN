using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Prompts;

/// <summary>The picture the focus indicator shows over interactables of a type (and its child types without their own).</summary>
public sealed class FocusIndicator
{
    /// <summary>The interactable type, such as <c>Interactable.Door</c>.</summary>
    public Tag Type { get; set; }

    /// <summary>The picture's path, as the interface loads it.</summary>
    public string Image { get; set; } = string.Empty;
}
