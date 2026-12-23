namespace Straylight.Kits.Driving;

/// <summary>How far someone is on their way into or out of a vehicle.</summary>
public enum BoardingStateType : byte
{
    None,
    Walking,
    Opening,
    Entering,
    Seated,
    Stopping,
    Leaving,
}
