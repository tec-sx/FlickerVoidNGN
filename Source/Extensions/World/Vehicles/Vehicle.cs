using System;
using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Extensions.Vehicles.Marks;
using Straylight.Extensions.Vehicles.Sounds;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Joints;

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

    /// <summary>How far through a stroke its oars are, 0 to 1.</summary>
    public float Stroke;

    /// <summary>How hard it is rowed, from 0 at rest to 1 ahead and -1 back.</summary>
    public float Rowing;

    /// <summary>Whether it stands in water, and deeper than its engine takes.</summary>
    public bool IsWet;
    public bool IsFlooded;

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

    /// <summary>Whether its lamps are on, the driver brakes, and which indicators blink.</summary>
    public bool HeadOn;
    public bool IsBraking;
    public IndicatorType Indicators;

    /// <summary>The light of each lamp of the model while it lights the world, or none; whether it may, and how far from the picture's middle it is.</summary>
    public Entity[] Lights = Array.Empty<Entity>();
    public bool LightsWorld;
    public float Distance;

    /// <summary>The share of its pull the engine gives, the revolutions it is heard at, and how fast its worst wheel slides.</summary>
    public float Pull;
    public float Rpm;
    public float Slip;

    /// <summary>The loops it is heard as while its engine runs, and what each wheel draws on the ground.</summary>
    public readonly VehicleVoice[] Voices = new VehicleVoice[5];
    public WheelMark[] Marks = Array.Empty<WheelMark>();

    /// <summary>How far the wipers are through going to and fro, 0 to 1.</summary>
    public float Wiping;

    public VehicleFile File
    {
        get
        {
            return Model.File;
        }
    }

    /// <summary>The rail it drives along by itself while nobody drives it, or none, and how fast at most.</summary>
    public Entity Route;
    public float RouteSpeed;

    /// <summary>The trailer it tows, or what tows it, and the ball it hangs on then.</summary>
    public Entity Trailer;
    public Entity Tractor;
    public JointHandle Coupling;

    /// <summary>Where it was made, and whether play did anything to it since, which a save keeps.</summary>
    public Vector3 MadePosition;
    public bool IsUsed;

    /// <summary>Whether its engine runs: someone drives it, or it follows a route.</summary>
    public bool Runs
    {
        get
        {
            return IsDriven || !Route.IsNone;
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
