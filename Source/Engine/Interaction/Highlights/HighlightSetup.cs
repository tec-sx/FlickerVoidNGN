using System.Numerics;

using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Engine.Interaction.Highlights;

/// <summary>How a focused interactable is highlighted: by outline or by material, in which colour, priority or material.</summary>
public sealed record HighlightSetup
{
    public HighlightType Type { get; init; } = HighlightType.Outline;

    [Color]
    public Vector3 Color { get; init; } = Vector3.One;

    /// <summary>An outline wins over other sources' outlines of lower priority on the same entity.</summary>
    public int Priority { get; init; } = 10;

    /// <summary>The <c>.fvmat</c> a <see cref="HighlightType.Material"/> highlight draws with.</summary>
    [ContentFile(".fvmat")]
    public string Material { get; init; } = string.Empty;
}
