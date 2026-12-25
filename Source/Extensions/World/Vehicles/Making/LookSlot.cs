using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Making;

/// <summary>What one run of a part's triangles is painted with, which side of the vehicle dents it, and the lamp it is the lens of.</summary>
internal struct LookSlot
{
    /// <summary>The material's number in the file; -1 for the default one.</summary>
    public int Material;
    public VehicleSideType Side;
    public VehicleLampType Lamp;

    /// <summary>Whether an indicator's lens is one of the left side's.</summary>
    public bool IsLeft;
}
