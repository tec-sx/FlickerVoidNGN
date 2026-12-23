namespace Straylight.Extensions.Vehicles.Rules;

/// <summary>What a rule may ask whether a vehicle is.</summary>
public enum VehicleStateType : byte
{
    Driven,
    Parked,
    Moving,
    Stalled,
    Overturned,
    Locked,
    Lit,
    Towing,
    Flooded,
}
