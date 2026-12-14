using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>Something interactors can use, as its definition says; while the game plays it is also an <see cref="ActiveInteractable"/>.</summary>
public struct Interactable
{
    public Interactable()
    {
    }

    /// <summary>The <see cref="InteractableDefinition"/> data asset.</summary>
    [ContentFile(".fvdata", DataType = "interactable")]
    public string Definition { get; set; } = string.Empty;

    /// <summary>Interactables, by name, kept suppressed until this one is completed, such as a door behind a lever.</summary>
    [EntityReference]
    public List<string> Dependencies { get; set; } = [];
}
