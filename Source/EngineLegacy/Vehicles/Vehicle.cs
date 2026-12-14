using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Vehicles;

/// <summary>A vehicle placed in a level: the file it is made from, whose parts are spawned under the entity.</summary>
public struct Vehicle
{
    [ContentFile(VehicleFile.Extension)]
    public required string File { get; set; }
}
