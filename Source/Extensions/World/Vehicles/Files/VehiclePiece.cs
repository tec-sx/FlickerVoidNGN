using System.Numerics;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>
/// One solid of a part: an outline seen from the side, drawn out across the vehicle. A box stands on its position, a cylinder lies
/// across it with its axle through it, and a profile's points are measured from it.
/// </summary>
public struct VehiclePiece
{
    public const int LeastPoints = 3;
    public const int MostPoints = 64;

    public VehiclePieceType Type;

    /// <summary>A box's width, height and length; a cylinder's radius, width and sides.</summary>
    public Vector3 Size;

    /// <summary>The radius of the hole through a cylinder, as a tyre's; 0 for a full one.</summary>
    public float Hole;

    /// <summary>A profile's points, forward and up, in either way round.</summary>
    public Vector2[] Outline;

    /// <summary>A profile's width where it is lowest and where it is highest.</summary>
    public Vector2 Width;

    /// <summary>How far a profile's highest leans to the left of its lowest; a side that closes in is one less than 0 on the left.</summary>
    public float Lean;

    /// <summary>How much is cut off the edges of both sides.</summary>
    public float Bevel;

    public Vector3 Position;
    public Quaternion Rotation;

    /// <summary>The <see cref="VehicleMaterial"/> it is painted with; empty for a hull's piece.</summary>
    public string Material;

    /// <summary>The lamp it is the lens of.</summary>
    public VehicleLampType Lamp;

    /// <summary>Whether it has a twin on the other side.</summary>
    public bool Mirror;
}
