using System.Numerics;

using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Interaction.Highlights;

/// <summary>How a focused interactable is highlighted: by outline or by material, in which colour, priority or material.</summary>
public sealed record HighlightSetup
{
    public HighlightType Type { get; set; } = HighlightType.Outline;

    [Color]
    public Vector3 Color { get; set; } = Vector3.One;

    /// <summary>An outline wins over other sources' outlines of lower priority on the same entity.</summary>
    public int Priority { get; set; } = 10;

    /// <summary>The <c>.fvmat</c> a <see cref="HighlightType.Material"/> highlight draws with.</summary>
    [ContentFile(".fvmat")]
    public string Material { get; set; } = string.Empty;
}
