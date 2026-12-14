namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>Which point of an interactable an interactor's occlusion test (its safe trace) must see before focusing it.</summary>
public enum OcclusionMode : byte
{
    /// <summary>Where the trace met it.</summary>
    Default,

    /// <summary>No test: it is focused through whatever stands between.</summary>
    None,

    /// <summary>Its focus point, where the focus indicator shows.</summary>
    Location,

    /// <summary>The nested entity named by <see cref="InteractableDefinition.OcclusionSocket"/>, such as a lock on a chest.</summary>
    Socket,
}
