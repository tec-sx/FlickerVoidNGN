namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>Where an interactor is in its use of interactables.</summary>
public enum InteractorState : byte
{
    /// <summary>No interactable is near.</summary>
    Idle,

    /// <summary>Interactables are near, and it looks for one to focus.</summary>
    Awake,

    /// <summary>Interactions are off for a reason, such as a cutscene or a menu.</summary>
    Suppressed,

    /// <summary>It is using an interactable.</summary>
    Interacting,
}
