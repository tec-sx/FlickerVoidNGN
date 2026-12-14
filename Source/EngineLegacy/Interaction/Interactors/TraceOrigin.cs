namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>Where an interactor's trace starts and which way it looks.</summary>
public enum TraceOrigin : byte
{
    /// <summary>From the interactor's eyes, the way it faces.</summary>
    Character,

    /// <summary>Along the live camera's line of sight, starting level with the interactor's eyes, as a shooter's crosshair aims.</summary>
    Camera,
}
