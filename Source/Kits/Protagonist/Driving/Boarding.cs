using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Kits.Driving;

/// <summary>One person on the way into or out of a vehicle.</summary>
internal sealed class Boarding
{
    public Entity Who;
    public Entity Vehicle;
    public int Seat;
    public BoardingStateType State;
    public float Seconds;

    /// <summary>The door they go through; empty for none.</summary>
    public string Door = string.Empty;

    /// <summary>Where they stand beside the vehicle, their feet, in the world.</summary>
    public Vector3 Stand;
    public Quaternion Facing;

    /// <summary>The way they slide between standing and sitting, in the vehicle's space.</summary>
    public Transform From;
    public Transform To;
}
