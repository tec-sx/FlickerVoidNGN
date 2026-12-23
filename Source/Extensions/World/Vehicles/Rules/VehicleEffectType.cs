namespace Straylight.Extensions.Vehicles.Rules;

/// <summary>What a rule does to a vehicle.</summary>
public enum VehicleEffectType : byte
{
    Lock,
    Unlock,
    OpenDoor,
    ShutDoor,
    SetCondition,
    Knock,
    Detach,
    Repair,
    Right,
    Park,
}
