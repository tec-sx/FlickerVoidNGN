namespace FlickerVoid.EngineLegacy.Interaction.Highlights;

/// <summary>Highlights its interactable while an interactor has it in focus, by its own setup or the game's default (<see cref="InteractionSettings.Highlight"/>).</summary>
public struct FocusHighlight
{
    public FocusHighlight()
    {
    }

    /// <summary>Used instead of the game's default; null uses the default.</summary>
    public HighlightSetup? Setup { get; set; }
}
