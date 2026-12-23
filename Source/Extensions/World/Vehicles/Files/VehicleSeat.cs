using System.Numerics;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>A place for one person: where they sit, which way they face, the door they use and where they stand to get in.</summary>
public struct VehicleSeat
{
    public string Id;

    /// <summary>Whoever sits here drives; one seat at most.</summary>
    public bool Drives;

    /// <summary>Where the person's origin goes, which is their feet when they stand.</summary>
    public Vector3 Sit;

    /// <summary>Degrees to the left of the nose.</summary>
    public float Facing;

    /// <summary>The part that is its door; empty for none.</summary>
    public string Door;

    public Vector3 Stand;

    /// <summary>Whether <see cref="LeftHand"/> and <see cref="RightHand"/> say where the driver holds on.</summary>
    public bool HasHands;

    public Vector3 LeftHand;
    public Vector3 RightHand;

    /// <summary>The animator's parameter that is 1 while someone sits here.</summary>
    public string Parameter;

    /// <summary>Whether the person is not drawn while they sit here.</summary>
    public bool Hidden;
}
