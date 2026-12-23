namespace Straylight.Extensions.Vehicles.Making;

/// <summary>What one run of a part's triangles is painted with, and which side of the vehicle dents it.</summary>
internal struct LookSlot
{
    /// <summary>The material's number in the file; -1 for the default one.</summary>
    public int Material;
    public VehicleZoneType Zone;
}
