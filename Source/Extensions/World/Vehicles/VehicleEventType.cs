namespace Straylight.Extensions.Vehicles;

/// <summary>What befell a vehicle.</summary>
public enum VehicleEventType : byte
{
    /// <summary>Someone sat in it, or left it.</summary>
    Entered,
    Left,

    /// <summary>Someone wished to leave and there is nowhere to stand.</summary>
    Blocked,
}
