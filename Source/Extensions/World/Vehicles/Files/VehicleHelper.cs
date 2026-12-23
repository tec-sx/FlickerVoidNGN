using System.Numerics;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>A named place on a vehicle, such as its exhaust or where a camera looks from inside.</summary>
public struct VehicleHelper
{
    public string Name;
    public Vector3 Position;

    /// <summary>Degrees to the left of the nose.</summary>
    public float Yaw;
}
