namespace Straylight.Extensions.Vehicles.Files;

/// <summary>What a lamp of a vehicle is for.</summary>
public enum VehicleLampType : byte
{
    None,

    /// <summary>Lights the road ahead while the lamps are on.</summary>
    Head,

    /// <summary>Red behind while the lamps are on, and brighter while the driver brakes.</summary>
    Tail,

    /// <summary>Blinks for the side it is on.</summary>
    Indicator,
}
