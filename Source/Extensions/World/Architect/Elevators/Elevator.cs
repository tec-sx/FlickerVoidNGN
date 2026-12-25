using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>A lift of a building as it stands and moves: its stops from the lowest, its cab, who rides it, and what it was called for.</summary>
public sealed class Elevator
{
    public readonly Entity Building;
    public readonly int Id;

    internal readonly List<ElevatorRider> Riders = new List<ElevatorRider>();
    internal PlanElevator Plan;
    internal ElevatorStop[] Stops = Array.Empty<ElevatorStop>();
    internal Entity CabLeafA;
    internal Entity CabLeafB;
    internal Entity Lamp;

    /// <summary>In the building: the middle of the shaft, and which way its door faces.</summary>
    internal Transform Place;

    /// <summary>In the world, as last worked out: the shaft's middle at the building's height, and how it is turned.</summary>
    internal Vector3 Foot;
    internal Quaternion Turn;
    internal uint Calls;
    internal bool WentUp = true;
    internal float Quiet;

    /// <summary>Whether its ways for paths are made, and its cab and doors stand where it says.</summary>
    internal bool IsLinked;
    internal bool IsPut;

    internal Elevator(Entity building, PlanElevator plan)
    {
        Building = building;
        Id = plan.Id;
        Plan = plan;
        IsEnabled = true;
    }

    /// <summary>The floor one rides on, an entity of the building's.</summary>
    public Entity Cab { get; internal set; }

    /// <summary>The height of the cab's floor in the building.</summary>
    public float Height { get; internal set; }

    /// <summary>In metres a second, more than 0 on its way up.</summary>
    public float Velocity { get; internal set; }

    public ElevatorPhaseType Phase { get; internal set; }

    /// <summary>The stop it stands at, or stood at last.</summary>
    public int Stop { get; internal set; }

    /// <summary>The stop it is on its way to.</summary>
    public int Target { get; internal set; }

    /// <summary>How far its doors stand open, from 0 to 1.</summary>
    public float Door { get; internal set; }

    /// <summary>Whether it runs; one that does not takes no call.</summary>
    public bool IsEnabled { get; internal set; }

    public int StopCount
    {
        get
        {
            return Stops.Length;
        }
    }

    public ElevatorStop GetStop(int stop)
    {
        return Stops[stop];
    }

    /// <summary>Whether it was called to the stop and has not been there since.</summary>
    public bool IsCalled(int stop)
    {
        return (Calls >> stop & 1) != 0;
    }

    /// <summary>The number of the stop at the storey, or -1.</summary>
    public int FindStop(int storey)
    {
        for (int i = 0; i < Stops.Length; i++)
        {
            if (Stops[i].Storey == storey)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Whether somebody waits for it or is in it.</summary>
    public bool IsRiding(Entity who)
    {
        return FindRider(who) >= 0;
    }

    /// <summary>Whether it runs from now on. One switched off ends the ride it is on, lets everybody out and takes no call; paths go another way.</summary>
    public void SetEnabled(bool on)
    {
        IsEnabled = on;
        IsLinked = false;
        if (!on)
        {
            Calls = 0;
        }
    }

    /// <summary>Whether it stops at the stop from now on.</summary>
    public void SetStopEnabled(int stop, bool on)
    {
        Stops[stop].IsShut = !on;
        IsLinked = false;
        if (!on)
        {
            Calls &= ~(1u << stop);
        }
    }

    internal int FindRider(Entity who)
    {
        for (int i = 0; i < Riders.Count; i++)
        {
            if (Riders[i].Who == who)
            {
                return i;
            }
        }

        return -1;
    }

    // From the shaft's own space, its door toward +Z, to the world.
    internal Vector3 ToWorld(float x, float y, float z)
    {
        return Foot + Vector3.Transform(new Vector3(x, y, z), Turn);
    }
}
