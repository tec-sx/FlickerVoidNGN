namespace Straylight.Extensions.Vehicles.Files;

/// <summary>What a knock does: from the first speed on it dents where it lands, at the second it wrecks it.</summary>
public struct VehicleDamage
{
    /// <summary>In metres a second.</summary>
    public float DentSpeed;
    public float WreckSpeed;

    /// <summary>Whether a wrecked front stops the engine until it is repaired.</summary>
    public bool BreaksDown;
}
