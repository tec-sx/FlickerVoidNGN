using System.Numerics;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>
/// What makes a vehicle a boat: how it floats and what pushes it. A boat has no wheels, and its hull's lowest point is at 0.
/// </summary>
public sealed class VehicleBoat
{
    /// <summary>In metres a second squared, at full pull.</summary>
    public float Thrust;
    public float ReverseThrust;

    /// <summary>How hard the stern is pushed aside at full lock, in metres a second squared.</summary>
    public float Rudder;

    /// <summary>Where the propeller or the oars push, in the boat's space; out of the water it pushes nothing.</summary>
    public Vector3 Propeller;

    /// <summary>Seconds from one stroke of the oars to the next; 0 for an engine, which pushes evenly.</summary>
    public float StrokeSeconds;

    /// <summary>1 hangs in the water, more rides higher: at 3 a third of the hull is under.</summary>
    public float Buoyancy;
    public float LinearDrag;
    public float AngularDrag;

    /// <summary>How much bow wave, wake and foam it makes, 1 as much as its speed.</summary>
    public float Wake;
}
