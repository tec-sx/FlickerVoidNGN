namespace Straylight.Extensions.Vehicles.Rules;

/// <summary>What a rule does to a vehicle.</summary>
public enum VehicleEffectType : byte
{
    Set,
    OpenDoor,
    ShutDoor,
    SetCondition,
    Knock,
    Detach,
    Repair,
    Right,
    Park,
    Drive,
    Hitch,
    Unhitch,
}
