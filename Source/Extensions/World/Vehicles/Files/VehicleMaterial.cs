namespace Straylight.Extensions.Vehicles.Files;

/// <summary>One material of a vehicle under the name its pieces give, and what it becomes where the vehicle is dented (empty: it stays).</summary>
public struct VehicleMaterial
{
    public string Name;
    public string File;
    public string Dented;
}
