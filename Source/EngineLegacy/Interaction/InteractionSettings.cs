using FlickerVoid.EngineLegacy.Interaction.Highlights;
using FlickerVoid.EngineLegacy.Runtime.Debugging;

namespace FlickerVoid.EngineLegacy.Interaction;

/// <summary>The interaction's console variables (<c>interaction.</c>), which the settings file sets, and the default focus highlight.</summary>
public sealed class InteractionSettings
{
    /// <summary>Metres within which interactables wake for an interactor and an interactor wakes for them.</summary>
    public ConsoleVariable<float> NearDistance { get; } = ConsoleVariable.Create(
        "interaction.NearDistance",
        "Metres within which interactables wake for an interactor, and it for them.",
        15f);

    /// <summary>0 draws nothing, 1 the traces and the near range, 2 also the box of each interactable in range.</summary>
    public ConsoleVariable<int> DebugDraw { get; } = ConsoleVariable.Create(
        "interaction.Debug.Draw",
        "Draws the interactors' traces and near range: 0 off, 1 basic, 2 detailed.",
        0,
        saved: false);

    /// <summary>Whether the debug interface shows the readout of candidates, occlusion, offers and the last input.</summary>
    public ConsoleVariable<bool> DebugHud { get; } = ConsoleVariable.Create(
        "interaction.Debug.Hud",
        "Shows the readout of the interaction candidates, the occlusion test, the offers and the last input.",
        false,
        saved: false);

    /// <summary>How focused interactables with a <see cref="FocusHighlight"/> of no setup of their own are highlighted, which a game may change.</summary>
    public HighlightSetup Highlight { get; set; } = new();

    public IEnumerable<ConsoleVariable> Variables => [NearDistance, DebugDraw, DebugHud];
}
