using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>
/// Something that uses interactables, usually the protagonist: what kind it is, how close it must stand to use what it is focused on
/// (by a click, <see cref="FocusCommand"/>), and, with a definition, how it traces for interactables in front of it.
/// </summary>
public struct Interactor
{
    public Interactor()
    {
    }

    /// <summary>Matched against an interactable's compatible interactors, such as <c>Interactor.Player</c>; the definition's kind wins over it.</summary>
    public Tag Kind { get; set; }

    /// <summary>Metres from an interactable within which it can use it, while it doesn't trace.</summary>
    public float Reach { get; set; } = 1.5f;

    /// <summary>
    /// How high above its feet it reaches without the height counting against <see cref="Reach"/>, as a standing character reaches a
    /// door's handle or a button on the wall.
    /// </summary>
    public float Height { get; set; } = 2;

    /// <summary>
    /// The <see cref="InteractorDefinition"/> data asset: its kind, tags and blocked actions, and its trace modes; with one it traces
    /// for interactables and focuses the best it sees, and without one it is focused by commands, such as a click's.
    /// </summary>
    [ContentFile(".fvdata", DataType = "interactor")]
    public string Definition { get; set; } = string.Empty;

    /// <summary>How high above its feet its eyes are, where a <see cref="TraceOrigin.Character"/> trace starts.</summary>
    public float EyeHeight { get; set; } = 1.6f;

    /// <summary>Entities, by name, its trace passes through, as it does through its own body.</summary>
    [EntityReference]
    public List<string> Ignored { get; set; } = [];
}
