namespace Straylight.Extensions.Vehicles.Files;

/// <summary>Something of a vehicle that can be read but would drive badly.</summary>
public readonly struct VehicleFault
{
    public readonly VehicleFaultType Type;
    public readonly string Text;

    public VehicleFault(VehicleFaultType type, string text)
    {
        Type = type;
        Text = text;
    }
}
