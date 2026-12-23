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

    /// <summary>Who sits in each seat of the file, or none.</summary>
    public Entity[] Occupants = Array.Empty<Entity>();

    public bool IsLocked;

    /// <summary>What its driver asks, the lock its wheels have now, and the share of its grip the wet leaves.</summary>
    public VehicleControls Controls;
    public float Steer;
    public float Grip = 1;

    public VehicleFile File
    {
        get
        {
            return Model.File;
        }
    }

    /// <summary>Whether someone sits in the seat that drives.</summary>
    public bool IsDriven
    {
        get
        {
            int seat = Model.DrivingSeat;
            return seat >= 0 && !Occupants[seat].IsNone;
        }
    }
}
