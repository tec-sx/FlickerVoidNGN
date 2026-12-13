namespace FlickerVoid.EngineLegacy.Interaction.Debugging;

/// <summary>What the last input of the watched interactor did.</summary>
public enum DebugOutcome : byte
{
    None,
    Succeeded,

    /// <summary>Nothing was offered for it.</summary>
    NoPrompt,

    /// <summary>An offer's requirements were not met.</summary>
    Disabled,
}
