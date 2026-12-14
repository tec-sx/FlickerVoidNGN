namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>Where an interactable is in its use; <see cref="InteractableStates.IsTransitionAllowed"/> says which changes may happen.</summary>
public enum InteractableState : byte
{
    /// <summary>Ready to be used: an interactor is near.</summary>
    Awake,

    /// <summary>An interactor is using it.</summary>
    Interacting,

    /// <summary>Resting after a use, for its definition's cooldown.</summary>
    Cooldown,

    /// <summary>Every offer is used up; it can't be used again.</summary>
    Completed,

    /// <summary>No interactor is near.</summary>
    Idle,

    /// <summary>Interactions are off for a reason, such as a cutscene or another interactable it depends on.</summary>
    Suppressed,

    /// <summary>An interaction is paused, waiting for the player.</summary>
    Paused,
}
