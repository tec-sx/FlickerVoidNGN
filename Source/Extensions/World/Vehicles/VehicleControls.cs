namespace Straylight.Extensions.Vehicles;

/// <summary>What a driver asks of a vehicle. Who asks shapes nothing: the steering's speed, braking before going back and the top speed are the vehicle's own.</summary>
public struct VehicleControls
{
    /// <summary>From -1, back, to 1, forward.</summary>
    public float Throttle;

    /// <summary>From -1, full left, to 1, full right.</summary>
    public float Steer;

    /// <summary>From 0 to 1, as the hand brake.</summary>
    public float Brake;
    public float HandBrake;
}
