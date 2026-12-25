namespace Straylight.Extensions.Vehicles.Files;

/// <summary>What of a vehicle a <see cref="VehicleFault"/> is about.</summary>
public enum VehicleFaultType
{
    Material,
    Sound,
    Seat,

    /// <summary>How it stands on its wheels.</summary>
    Balance,

    /// <summary>How its engine moves it.</summary>
    Pull,
}
