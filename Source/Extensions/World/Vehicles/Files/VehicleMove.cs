using System.Numerics;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>
/// How a part turns: about the axis through the pivot, as far as the angle when the door is open, the lock is full right or the wiper
/// is across, or as an oar goes with the strokes.
/// </summary>
public struct VehicleMove
{
    public VehicleMoveType Type;
    public Vector3 Pivot;
    public Vector3 Axis;

    /// <summary>In degrees.</summary>
    public float Angle;
}
