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

    /// <summary>In the order of the file's parts; none for one that came off.</summary>
    public Entity[] Parts = Array.Empty<Entity>();

    /// <summary>How far each part is along its move (a door open, the lock from left to right), and whether each door is to be open.</summary>
    public float[] Moved = Array.Empty<float>();
    public bool[] Open = Array.Empty<bool>();

    /// <summary>From the front axle to the rear, left before right.</summary>
    public Entity[] Wheels = Array.Empty<Entity>();

    /// <summary>Who sits in each seat of the file, or none.</summary>
    public Entity[] Occupants = Array.Empty<Entity>();

    public bool IsLocked;

    /// <summary>1 for a sound side to 0 for a wrecked one, by <see cref="VehicleSideType"/>.</summary>
    public float[] Condition = { 1, 1, 1, 1, 1 };

    /// <summary>Whether it lies on its side or its roof.</summary>
    public bool IsOverturned;

    /// <summary>Where it last stood with nobody driving.</summary>
    public Vector3 ParkedPosition;
    public Quaternion ParkedRotation;

    /// <summary>What its driver asks, the lock its wheels have now, and the share of its grip the wet leaves.</summary>
    public VehicleControls Controls;
    public float Steer;
    public float Grip = 1;

    /// <summary>How far the wipers are through going to and fro, 0 to 1.</summary>
    public float Wiping;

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
