using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles;

/// <summary>
/// What befell a vehicle in the last frame, in the game's list of them (<c>game.Events.Get&lt;VehicleEvent&gt;()</c>), which is filled
/// once the bodies have moved and kept until they have moved again.
/// </summary>
public readonly struct VehicleEvent
{
    public readonly Entity Vehicle;
    public readonly VehicleEventType Type;

    /// <summary>The person, or none.</summary>
    public readonly Entity Who;

    /// <summary>The seat, by its number in the file.</summary>
    public readonly int Index;

    public VehicleEvent(Entity vehicle, VehicleEventType type, Entity who, int index)
    {
        Vehicle = vehicle;
        Type = type;
        Who = who;
        Index = index;
    }
}
