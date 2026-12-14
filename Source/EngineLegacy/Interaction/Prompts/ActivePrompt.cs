using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactors;

namespace FlickerVoid.EngineLegacy.Interaction.Prompts;

/// <summary>
/// What the interface shows of an interactor's interaction while playing: what it is focused on, the offers listed (none for an
/// interactable that hides them), the focus indicator's picture and type, its mode's overlay, and the interaction's progress and end.
/// </summary>
public sealed class ActivePrompt
{
    public InteractionUiSettings Settings { get; set; } = new();

    public Entity Focus { get; set; } = Entity.Null;

    public IReadOnlyList<OfferView> Offers { get; set; } = [];

    public string Indicator { get; set; } = string.Empty;

    public Tag IndicatorType { get; set; }

    /// <summary>The view the interactor's mode lays over the screen; empty for none.</summary>
    public string Overlay { get; set; } = string.Empty;

    /// <summary>The action under way and how far it has come; none and 0 while nothing is.</summary>
    public Tag Action { get; set; }

    public float Progress { get; set; }

    /// <summary>The last action that ended, and whether it succeeded.</summary>
    public Tag EndedAction { get; set; }

    public bool EndedWell { get; set; }
}
