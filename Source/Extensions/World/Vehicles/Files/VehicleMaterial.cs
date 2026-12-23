namespace Straylight.Extensions.Vehicles.Files;

/// <summary>
/// One material of a vehicle under the name its pieces give, what it becomes where the vehicle is dented, and as the lens of a lamp
/// that is lit and of one that is lit up brightly, as a tail lamp by the brakes; an empty one changes nothing.
/// </summary>
public struct VehicleMaterial
{
    public string Name;
    public string File;
    public string Dented;
    public string Lit;
    public string Bright;
}
