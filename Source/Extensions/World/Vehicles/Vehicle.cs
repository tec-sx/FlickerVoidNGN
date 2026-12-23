using System;
using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles;

/// <summary>One vehicle in the world: what it was made from, the entities it is seen as and how it stands now.</summary>
internal sealed class Vehicle
{
    public Entity Entity;
    public VehicleModel Model = null!;

    /// <summary>In the order of the file's parts.</summary>
    public Entity[] Parts = Array.Empty<Entity>();

    /// <summary>From the front axle to the rear, left before right.</summary>
    public Entity[] Wheels = Array.Empty<Entity>();

    public bool IsLocked;

    public VehicleFile File
    {
        get
        {
            return Model.File;
        }
    }
}
