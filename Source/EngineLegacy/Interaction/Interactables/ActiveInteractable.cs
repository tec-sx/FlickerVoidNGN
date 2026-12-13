using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>
/// An interactable while the game plays: its loaded definition, its state, the uses its offers have left, the cooldown left, why it
/// is suppressed and which interactor has it in focus.
/// </summary>
public struct ActiveInteractable
{
    public ActiveInteractable()
    {
    }

    public InteractableDefinition Definition { get; set; } = new();

    public InteractableState State { get; set; }

    /// <summary>Uses left per offer, in the definition's order; -1 is unlimited.</summary>
    public int[] Uses { get; set; } = [];

    /// <summary>Seconds of cooldown left.</summary>
    public float Cooldown { get; set; }

    /// <summary>Why it is suppressed (<c>Interaction.Suppression.*</c>); it is suppressed while any reason is held.</summary>
    public List<Tag> Suppressions { get; set; } = [];

    /// <summary>The interactor that has it in focus, or <see cref="Entity.Null"/>.</summary>
    public Entity Interactor { get; set; } = Entity.Null;

    public readonly bool CanInteract => State is InteractableState.Awake or InteractableState.Paused;
}
