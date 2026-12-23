namespace Straylight.Extensions.Architect.Elevators;

/// <summary>What happens to lifts and to who rides them.</summary>
public enum ElevatorEventType : byte
{
    Called,

    /// <summary>The cab left the stop.</summary>
    Left,

    /// <summary>The cab stands at the stop.</summary>
    Arrived,
    Opened,
    Shut,

    /// <summary>Something in the doorway kept the doors from shutting.</summary>
    Blocked,

    /// <summary>Somebody stepped in at the stop.</summary>
    SteppedIn,

    /// <summary>Somebody stepped out at the stop.</summary>
    SteppedOut,
}
