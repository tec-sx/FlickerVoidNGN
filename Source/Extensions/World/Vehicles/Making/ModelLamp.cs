using System.Numerics;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Making;

/// <summary>One lamp of a model: the lens it shines through and where its light stands, just outside it.</summary>
internal struct ModelLamp
{
    public VehicleLampType Type;
    public int Part;

    /// <summary>The side that breaks it, and whether it is on the left.</summary>
    public VehicleSideType Side;
    public bool IsLeft;

    /// <summary>About its part's origin, and whether it shines behind.</summary>
    public Vector3 Position;
    public bool ShinesBack;
}
