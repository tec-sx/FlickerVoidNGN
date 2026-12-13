namespace FlickerVoid.EngineLegacy.Interaction.Highlights;

/// <summary>How a focused interactable is highlighted.</summary>
public enum HighlightType : byte
{
    /// <summary>An outline request (<c>Outline.*</c>) in the setup's colour, which wins over lower priorities, such as the scanner's.</summary>
    Outline,

    /// <summary>Its meshes and its nested ones are drawn with the setup's material until it loses the focus.</summary>
    Material,
}
