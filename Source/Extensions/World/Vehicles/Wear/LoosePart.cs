using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Wear;

/// <summary>A part that came off its vehicle and lies about.</summary>
internal struct LoosePart
{
    public Vehicle Vehicle;
    public Entity Entity;

    /// <summary>Its number among the file's parts.</summary>
    public int Part;
}
