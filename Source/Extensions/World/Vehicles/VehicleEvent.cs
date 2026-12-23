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

    /// <summary>The person who sits or sat, what it met, or the part that came off; or none.</summary>
    public readonly Entity Who;

    /// <summary>The seat or the part by its number in the file, or the side (<see cref="VehicleSideType"/>).</summary>
    public readonly int Index;

    /// <summary>How fast the two met in a crash, in metres a second.</summary>
    public readonly float Speed;

    public VehicleEvent(Entity vehicle, VehicleEventType type, Entity who, int index, float speed)
    {
        Vehicle = vehicle;
        Type = type;
        Who = who;
        Index = index;
        Speed = speed;
    }
}
