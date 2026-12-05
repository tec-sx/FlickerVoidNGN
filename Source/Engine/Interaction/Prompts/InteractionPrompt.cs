using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Engine.Interaction.Prompts;

/// <summary>Keeps what the interface shows of its interactor's interaction (an <see cref="ActivePrompt"/>); needs an interactor on the same entity.</summary>
public struct InteractionPrompt
{
    public InteractionPrompt()
    {
    }

    /// <summary>The <see cref="InteractionUiSettings"/> data asset (type <c>interactionUi</c>); empty shows no indicator pictures.</summary>
    [ContentFile(".fvdata", DataType = "interactionUi")]
    public string Settings { get; set; } = string.Empty;
}
